using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Features.Pharmacy.Dispensing;

// ---- Reverse a dispense as a correction (spec §28, HIS-056) -----------------------------------
//
// A return records what came back from the ward. A reversal says the dispense should not have
// happened: wrong patient, wrong product, wrong quantity, caught before anything reached the
// patient. The two differ in what the record ends up saying, so they are separate commands:
//
//   * the whole dispense is undone, never a part of it -- a partial correction is a return;
//   * stock goes back through a paired Inventory reversal on the same lot, not a receipt or a
//     return, so valuation and FEFO both read "this never left";
//   * Billing gets a credit per line keyed the same way the charge was;
//   * the controlled-drug register gets a witnessed entry linked to the issue it undoes.
//
// Guards, in the order they are cheapest to check: the dispense must be final and inside the
// reversal window; nothing may have been administered from it; a compounded preparation cannot
// go back on a shelf; and controlled medication needs a second person.

/// <summary>What the reversal did, for the caller to show and the audit row to quote.</summary>
public sealed record DispenseReversalDto(
    Guid DispenseId,
    string Number,
    DateTimeOffset ReversedAt,
    Guid ReversedByUserId,
    Guid? WitnessUserId,
    string Reason,
    decimal RestoredQuantity,
    int ControlledEntriesPosted,
    IReadOnlyList<DispenseReversalLineDto> Lines);

public sealed record DispenseReversalLineDto(
    Guid DispenseLineId,
    Guid InventoryItemId,
    decimal Quantity,
    Guid? StockLotId,
    Guid? IssueInventoryTransactionId,
    Guid ReversalInventoryTransactionId);

public sealed record ReverseDispenseCommand(Guid DispenseId, string Reason, Guid? WitnessUserId = null)
    : ICommand<Result<DispenseReversalDto>>, IRequirePermission, IAuditableAction
{
    public const string ReversePermissionCode = "pharmacy:dispense:reverse";

    public string PermissionCode => ReversePermissionCode;

    public string EntityName => "Dispense";

    public string? EntityId => DispenseId.ToString();

    public string? Summary => $"Reverse dispense as a correction: {Reason?.Trim()}";
}

public sealed class ReverseDispenseCommandValidator : AbstractValidator<ReverseDispenseCommand>
{
    public ReverseDispenseCommandValidator()
    {
        RuleFor(x => x.DispenseId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required to reverse a dispense.").MaximumLength(500);
    }
}

public sealed class ReverseDispenseCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IControlledDrugRegistrar controlledDrugRegistrar,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IOptions<PharmacyOptions> options) : IRequestHandler<ReverseDispenseCommand, Result<DispenseReversalDto>>
{
    public const string ReasonCode = "PHARMACY-DISPENSE-REVERSAL";

    public async Task<Result<DispenseReversalDto>> Handle(ReverseDispenseCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } pharmacistId)
            return Result.Failure<DispenseReversalDto>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var dispense = await dbContext.Dispenses
            .FirstOrDefaultAsync(d => d.Id == request.DispenseId, cancellationToken);

        if (dispense is null)
            return Result.Failure<DispenseReversalDto>(Error.NotFound("Dispense.NotFound", "The requested dispense does not exist."));

        if (dispense.Status is DispenseStatus.Reversed)
            return Result.Failure<DispenseReversalDto>(Error.Conflict("Dispense.AlreadyReversed", "This dispense has already been reversed."));

        if (!dispense.IsFinal || dispense.FinalizedAt is not { } finalizedAt)
        {
            return Result.Failure<DispenseReversalDto>(Error.Conflict(
                "Dispense.NotReversible", "Only a finalized dispense can be reversed -- nothing else has moved stock."));
        }

        var now = clock.UtcNow;
        var window = TimeSpan.FromHours(Math.Max(0, options.Value.DispenseReversalWindowHours));

        if (now - finalizedAt > window)
        {
            return Result.Failure<DispenseReversalDto>(Error.Conflict(
                "Dispense.ReversalWindowExpired",
                $"The dispense was finalized more than {options.Value.DispenseReversalWindowHours} hours ago and can no longer be reversed; record a return instead."));
        }

        var lines = await dbContext.DispenseLines
            .Where(l => l.DispenseId == dispense.Id)
            .OrderBy(l => l.Id)
            .ToListAsync(cancellationToken);

        if (lines.Count == 0)
            return Result.Failure<DispenseReversalDto>(Error.Conflict("Dispense.NoLines", "The dispense has no lines to reverse."));

        var order = await dbContext.PharmacyOrders
            .FirstOrDefaultAsync(o => o.Id == dispense.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure<DispenseReversalDto>(Error.Conflict("Dispense.OrderMissing", "The order this dispense filled no longer exists."));

        // Given doses are compared in memory: a handful of rows per order, and the SQLite-backed
        // tests cannot compare DateTimeOffset in SQL.
        var givenAt = await dbContext.MedicationAdministrations.AsNoTracking()
            .Where(a => a.MedicationOrderId == order.MedicationOrderId && a.Status == MedicationAdministrationStatus.Given)
            .Select(a => a.AdministeredAt)
            .ToListAsync(cancellationToken);

        if (givenAt.Any(at => at is null || at >= finalizedAt))
        {
            return Result.Failure<DispenseReversalDto>(Error.Conflict(
                "Dispense.Administered", "A dose has been administered from this dispense; record a return for what remains instead."));
        }

        var compounded = await dbContext.CompoundingOrders.AsNoTracking()
            .AnyAsync(c => c.PharmacyOrderId == dispense.PharmacyOrderId, cancellationToken);

        if (compounded)
        {
            return Result.Failure<DispenseReversalDto>(Error.Conflict(
                "Dispense.CompoundedNotReversible", "A compounded preparation cannot go back on the shelf; record a return with waste instead."));
        }

        var alreadyReturned = await dbContext.PharmacyReturns.AsNoTracking()
            .AnyAsync(r => r.DispenseId == dispense.Id, cancellationToken);

        if (alreadyReturned)
        {
            return Result.Failure<DispenseReversalDto>(Error.Conflict(
                "Dispense.PartiallyReturned", "Part of this dispense has already been returned; the rest can only be returned, not reversed."));
        }

        var conceptIds = lines.Select(l => l.MedicationConceptId).Distinct().ToList();
        var hasControlled = await dbContext.MedicationConcepts.AsNoTracking()
            .AnyAsync(c => conceptIds.Contains(c.Id) && c.IsControlled, cancellationToken);

        if (hasControlled)
        {
            if (request.WitnessUserId is not { } witnessId)
            {
                return Result.Failure<DispenseReversalDto>(Error.Validation(
                    "Dispense.WitnessRequired", "Reversing controlled medication requires a witness."));
            }

            if (witnessId == pharmacistId)
            {
                return Result.Failure<DispenseReversalDto>(Error.Validation(
                    "Dispense.WitnessRequired", "The witness must be a different person from the pharmacist reversing."));
            }

            var witnessExists = await dbContext.AppUsers.AsNoTracking().AnyAsync(u => u.Id == witnessId, cancellationToken);

            if (!witnessExists)
                return Result.Failure<DispenseReversalDto>(Error.Validation("Dispense.InvalidWitness", "The specified witness does not exist."));
        }

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == dispense.PharmacyLocationId, cancellationToken);

        if (location is null)
            return Result.Failure<DispenseReversalDto>(Error.Validation("Dispense.InvalidLocation", "The dispensing pharmacy location no longer exists."));

        // ---- Stock back, one paired reversal per issued line --------------------------------

        var reversalByLine = new Dictionary<Guid, Guid>();
        var resultLines = new List<DispenseReversalLineDto>();

        foreach (var line in lines)
        {
            if (line.InventoryTransactionId is not { } issueId)
            {
                return Result.Failure<DispenseReversalDto>(Error.Conflict(
                    "Dispense.LineNotIssued", "A line on this dispense never moved stock, so there is nothing to reverse."));
            }

            var reversal = await stockGateway.ReverseIssueAsync(
                new StockIssueReversalRequest(issueId, $"{line.StockSourceKey}-REV", ReasonCode), cancellationToken);

            if (reversal.IsFailure)
                return Result.Failure<DispenseReversalDto>(reversal.FirstError);

            reversalByLine[line.Id] = reversal.Value;
            resultLines.Add(new DispenseReversalLineDto(
                line.Id, line.InventoryItemId, line.Quantity, line.StockLotId, issueId, reversal.Value));
        }

        // ---- The order is open again for what the dispense had covered -----------------------

        var restored = lines.Sum(l => l.Quantity);

        try
        {
            order.ReverseDispensed(restored, now);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<DispenseReversalDto>(Error.Conflict("Dispense.ExceedsDispensed", ex.Message));
        }

        // ---- Register, status, events ---------------------------------------------------------

        var controlledEntries = 0;

        if (hasControlled)
        {
            var registered = await controlledDrugRegistrar.RecordDispenseReversalAsync(
                dispense.PharmacyLocationId, lines, reversalByLine, pharmacistId, request.WitnessUserId!.Value, now, cancellationToken);

            if (registered.IsFailure)
                return Result.Failure<DispenseReversalDto>(registered.FirstError);

            controlledEntries = registered.Value;
        }

        try
        {
            dispense.MarkReversed(pharmacistId, request.Reason, now, hasControlled ? request.WitnessUserId : null);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<DispenseReversalDto>(Error.Conflict("Dispense.NotReversible", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<DispenseReversalDto>(Error.Validation("Dispense.InvalidRequest", ex.Message));
        }

        foreach (var line in lines)
        {
            dispense.RaiseLineChargeReversed(
                line.Id, line.MedicationConceptId, line.MedicationProductId, line.InventoryItemId,
                line.Quantity, reversalByLine[line.Id]);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new DispenseReversalDto(
            dispense.Id,
            dispense.Number,
            now,
            pharmacistId,
            dispense.ReversalWitnessUserId,
            dispense.ReversalReason!,
            restored,
            controlledEntries,
            resultLines));
    }
}
