using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.DoseSafety;
using GreenLand.Application.Features.Pharmacy.Routing;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;

// Inventory has a ReturnDisposition of its own for supplier returns. This file means the pharmacy
// one -- what happens to medication a ward hands back -- so it is named explicitly rather than left
// to using-order.
using ReturnDisposition = GreenLand.Domain.Entities.Pharmacy.ReturnDisposition;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Dispensing;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record ReturnableLineDto(
    Guid DispenseLineId,
    Guid DispenseId,
    string DispenseNumber,
    Guid MedicationConceptId,
    string MedicationName,
    Guid MedicationProductId,
    string ProductBrandName,
    decimal DispensedQuantity,
    decimal AlreadyReturnedQuantity,
    decimal ReturnableQuantity,
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    bool IsControlled,
    bool IsExpired,
    bool CanRestock,
    string? RestockBlockedReason,
    /* HIS-093: what the facility's policy proposes, and every reason it is not a restock. */
    ReturnDisposition ProposedDisposition = ReturnDisposition.Restock,
    IReadOnlyList<ReturnIneligibilityReason>? IneligibilityReasons = null);

public sealed record PharmacyReturnLineDto(
    Guid Id,
    Guid DispenseLineId,
    Guid MedicationConceptId,
    string MedicationName,
    decimal Quantity,
    ReturnDisposition Disposition,
    Guid? DispositionReasonItemId,
    string? DispositionReasonName,
    string? LotNumber,
    Guid? InventoryTransactionId,
    string? Notes);

public sealed record PharmacyReturnDto(
    Guid Id,
    string Number,
    Guid DispenseId,
    string DispenseNumber,
    Guid PharmacyOrderId,
    Guid PatientId,
    string PatientName,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    PharmacyReturnStatus Status,
    Guid ReceivedByUserId,
    string ReceivedByName,
    Guid? WitnessUserId,
    string? WitnessName,
    Guid? ReasonItemId,
    string? ReasonName,
    string? Notes,
    DateTimeOffset ReturnedAt,
    DateTimeOffset? CompletedAt,
    string? StockCommitError,
    IReadOnlyList<PharmacyReturnLineDto> Lines);

// ---- What can come back ----------------------------------------------------------------------

/// <summary>
/// The lines of a dispense that still have quantity to come back, with the eligibility the spec asks
/// for already worked out (§28): an expired or recalled lot can be returned but never restocked, and
/// a controlled medication needs a witness. The screen shows the reason rather than silently hiding
/// the option, so the pharmacist knows why.
/// </summary>
/// <param name="PackagingIntact">What the person holding it says. Null is "nobody has said", which the policy may treat as a blocker.</param>
public sealed record GetReturnableLinesQuery(Guid DispenseId, bool? PackagingIntact = null)
    : IQuery<Result<IReadOnlyList<ReturnableLineDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:returns:read";
}

public sealed class GetReturnableLinesQueryHandler(
    IApplicationDbContext dbContext, IDateTimeProvider clock, IReturnEligibilityPolicyResolver policies)
    : IRequestHandler<GetReturnableLinesQuery, Result<IReadOnlyList<ReturnableLineDto>>>
{
    public async Task<Result<IReadOnlyList<ReturnableLineDto>>> Handle(
        GetReturnableLinesQuery request, CancellationToken cancellationToken)
    {
        var dispense = await dbContext.Dispenses.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == request.DispenseId, cancellationToken);

        if (dispense is null)
            return Result.Failure<IReadOnlyList<ReturnableLineDto>>(Error.NotFound("Dispense.NotFound", "The requested dispense does not exist."));

        if (!dispense.IsFinal)
        {
            return Result.Failure<IReadOnlyList<ReturnableLineDto>>(Error.Conflict(
                "Dispense.NotFinalized", "Nothing can be returned against a dispense that never issued stock."));
        }

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var rows = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => l.DispenseId == request.DispenseId)
            .Select(l => new
            {
                Line = l,
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                IsControlled = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => c.IsControlled).FirstOrDefault(),
                ProductName = dbContext.MedicationProducts.Where(p => p.Id == l.MedicationProductId)
                    .Select(p => p.BrandNameEn).FirstOrDefault(),
                Returned = dbContext.PharmacyReturnLines
                    .Where(r => r.DispenseLineId == l.Id)
                    .Sum(r => (decimal?)r.Quantity) ?? 0m,
                Lot = dbContext.StockLots.Where(lot => lot.Id == l.StockLotId)
                    .Select(lot => new { lot.ExpiryDate, lot.IsRecallBlocked }).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        // The facility's rules and everything §28 asks about each line (HIS-093). Expired and
        // recalled are two of the seven now, rather than the only two.
        var policy = await policies.ResolveAsync(
            await PharmacyFacilityLocator.OfLocationAsync(dbContext, dispense.PharmacyLocationId, cancellationToken),
            cancellationToken);

        var eligibility = await ReturnEligibilityReader.ForDispenseAsync(
            dbContext, request.DispenseId, clock.UtcNow, request.PackagingIntact, cancellationToken);

        var items = rows.Select(r =>
        {
            var isExpired = r.Lot?.ExpiryDate is { } expiry && expiry < today;

            var proposal = eligibility.TryGetValue(r.Line.Id, out var inputs)
                ? ReturnEligibility.Evaluate(inputs, policy)
                : new ReturnDispositionProposal(ReturnDisposition.Restock, []);

            // Every reason, not only the first: a pharmacist who fixes the packaging wants to see
            // that the cold chain is still against them.
            var blockedReason = proposal.CanRestock
                ? null
                : string.Join(" ", proposal.Reasons
                    .Where(reason => reason is not ReturnIneligibilityReason.ControlledSubstance)
                    .Select(ReturnEligibility.Describe));

            return new ReturnableLineDto(
                r.Line.Id,
                r.Line.DispenseId,
                dispense.Number,
                r.Line.MedicationConceptId,
                r.MedicationName ?? string.Empty,
                r.Line.MedicationProductId,
                r.ProductName ?? string.Empty,
                r.Line.Quantity,
                r.Returned,
                Math.Max(0, r.Line.Quantity - r.Returned),
                r.Line.StockLotId,
                r.Line.LotNumber,
                r.Lot?.ExpiryDate,
                r.IsControlled,
                isExpired,
                proposal.CanRestock,
                blockedReason,
                proposal.Proposed,
                proposal.Reasons);
        }).ToList();

        return Result.Success<IReadOnlyList<ReturnableLineDto>>(items);
    }
}

// ---- Read returns ----------------------------------------------------------------------------

internal static class PharmacyReturnReader
{
    internal static async Task<List<PharmacyReturnDto>> BuildAsync(
        IApplicationDbContext dbContext, IQueryable<PharmacyReturn> query, CancellationToken cancellationToken)
    {
        var returns = await query.ToListAsync(cancellationToken);

        if (returns.Count == 0)
            return [];

        var ids = returns.Select(r => r.Id).ToList();

        var lines = await dbContext.PharmacyReturnLines.AsNoTracking()
            .Where(l => ids.Contains(l.PharmacyReturnId))
            .Select(l => new
            {
                Line = l,
                MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => c.GenericNameEn).FirstOrDefault(),
                ReasonName = dbContext.ClinicalCatalogItems.Where(i => i.Id == l.DispositionReasonItemId)
                    .Select(i => i.NameEn).FirstOrDefault(),
                LotNumber = dbContext.StockLots.Where(lot => lot.Id == l.StockLotId)
                    .Select(lot => lot.LotNumber).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var dispenseIds = returns.Select(r => r.DispenseId).Distinct().ToList();
        var dispenseNumbers = await dbContext.Dispenses.AsNoTracking()
            .Where(d => dispenseIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, d => d.Number, cancellationToken);

        var patientIds = returns.Select(r => r.PatientId).Distinct().ToList();
        var patients = await dbContext.Patients.AsNoTracking()
            .Where(p => patientIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name.FirstName, p.Name.LastName })
            .ToDictionaryAsync(p => p.Id, p => $"{p.FirstName} {p.LastName}", cancellationToken);

        var locationIds = returns.Select(r => r.PharmacyLocationId).Distinct().ToList();
        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var userIds = returns.Select(r => r.ReceivedByUserId)
            .Concat(returns.Where(r => r.WitnessUserId is not null).Select(r => r.WitnessUserId!.Value))
            .Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
            .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}", cancellationToken);

        var reasonIds = returns.Where(r => r.ReasonItemId is not null).Select(r => r.ReasonItemId!.Value).Distinct().ToList();
        var reasons = reasonIds.Count == 0
            ? []
            : await dbContext.ClinicalCatalogItems.AsNoTracking()
                .Where(i => reasonIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, i => i.NameEn, cancellationToken);

        return returns.Select(r => new PharmacyReturnDto(
            r.Id,
            r.Number,
            r.DispenseId,
            dispenseNumbers.GetValueOrDefault(r.DispenseId, string.Empty),
            r.PharmacyOrderId,
            r.PatientId,
            patients.GetValueOrDefault(r.PatientId, string.Empty),
            r.PharmacyLocationId,
            locations.GetValueOrDefault(r.PharmacyLocationId, string.Empty),
            r.Status,
            r.ReceivedByUserId,
            users.GetValueOrDefault(r.ReceivedByUserId, string.Empty),
            r.WitnessUserId,
            r.WitnessUserId is { } witness ? users.GetValueOrDefault(witness) : null,
            r.ReasonItemId,
            r.ReasonItemId is { } reason ? reasons.GetValueOrDefault(reason) : null,
            r.Notes,
            r.ReturnedAt,
            r.CompletedAt,
            r.StockCommitError,
            lines.Where(l => l.Line.PharmacyReturnId == r.Id).Select(l => new PharmacyReturnLineDto(
                l.Line.Id,
                l.Line.DispenseLineId,
                l.Line.MedicationConceptId,
                l.MedicationName ?? string.Empty,
                l.Line.Quantity,
                l.Line.Disposition,
                l.Line.DispositionReasonItemId,
                l.ReasonName,
                l.LotNumber,
                l.Line.InventoryTransactionId,
                l.Line.Notes)).ToList())).ToList();
    }
}

public sealed record ListPharmacyReturnsQuery(
    Guid? DispenseId = null, Guid? PatientId = null, int Limit = 100)
    : IQuery<Result<IReadOnlyList<PharmacyReturnDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:returns:read";
}

public sealed class ListPharmacyReturnsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPharmacyReturnsQuery, Result<IReadOnlyList<PharmacyReturnDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyReturnDto>>> Handle(
        ListPharmacyReturnsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PharmacyReturns.AsNoTracking();

        if (request.DispenseId is { } dispenseId)
            query = query.Where(r => r.DispenseId == dispenseId);

        if (request.PatientId is { } patientId)
            query = query.Where(r => r.PatientId == patientId);

        var rows = await PharmacyReturnReader.BuildAsync(
            dbContext, query.Take(Math.Clamp(request.Limit, 1, 500)), cancellationToken);

        // Newest-first after materializing: SQLite cannot ORDER BY a DateTimeOffset.
        var sorted = rows.OrderByDescending(r => r.ReturnedAt).ToList();

        return Result.Success<IReadOnlyList<PharmacyReturnDto>>(sorted);
    }
}

// ---- Record a return -------------------------------------------------------------------------

public sealed record PharmacyReturnLineInput(
    Guid DispenseLineId,
    decimal Quantity,
    ReturnDisposition Disposition,
    Guid? DispositionReasonItemId = null,
    string? Notes = null);

/// <summary>
/// Records medication coming back and moves the stock (spec §28). Like finalizing a dispense, this is
/// one transactional write: the return lines, the Inventory movements and the order's dispensed
/// quantity all commit together, and any refused stock movement fails the whole command.
///
/// Restock and waste take different Inventory paths -- a restock returns quantity to available stock,
/// waste posts a disposal -- so "returned" never quietly means "back on the shelf".
/// </summary>
public sealed record RecordPharmacyReturnCommand(
    Guid DispenseId,
    IReadOnlyList<PharmacyReturnLineInput> Lines,
    Guid? WitnessUserId = null,
    Guid? ReasonItemId = null,
    string? Notes = null,
    /// <summary>The nurse or patient representative handing it back (spec §22; HIS-090).</summary>
    Guid? ReturnedByUserId = null,
    /// <summary>Whether the packaging is confirmed unopened and undamaged (spec §28; HIS-093). Null is "nobody has said".</summary>
    bool? PackagingIntact = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:returns:record";

    public string EntityName => "PharmacyReturn";

    public string? EntityId => DispenseId.ToString();
}

public sealed class RecordPharmacyReturnCommandValidator : AbstractValidator<RecordPharmacyReturnCommand>
{
    public RecordPharmacyReturnCommandValidator()
    {
        RuleFor(x => x.DispenseId).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty().WithMessage("A return must have at least one line.");
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.DispenseLineId).NotEmpty();
            line.RuleFor(l => l.Quantity).GreaterThan(0);
            line.RuleFor(l => l.Disposition).IsInEnum();
            line.RuleFor(l => l.Notes).MaximumLength(1000);
            line.RuleFor(l => l.DispositionReasonItemId).NotNull()
                .When(l => l.Disposition is not ReturnDisposition.Restock)
                .WithMessage("Waste and quarantine require a coded reason.");
        });
    }
}

public sealed class RecordPharmacyReturnCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IControlledDrugRegistrar controlledDrugRegistrar,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IPharmacyUnitConversionService unitConversions,
    IReturnEligibilityPolicyResolver returnPolicies) : IRequestHandler<RecordPharmacyReturnCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordPharmacyReturnCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } pharmacistId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var dispense = await dbContext.Dispenses.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == request.DispenseId, cancellationToken);

        if (dispense is null)
            return Result.Failure<Guid>(Error.NotFound("Dispense.NotFound", "The requested dispense does not exist."));

        if (!dispense.IsFinal)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Dispense.NotFinalized", "Nothing can be returned against a dispense that never issued stock."));
        }

        var context = await LoadLineContextAsync(request, cancellationToken);
        if (context.IsFailure)
            return Result.Failure<Guid>(context.FirstError);

        var lineContext = context.Value;

        // The facility's rules, and what is known about each line coming back (spec §28; HIS-093).
        var returnPolicy = await returnPolicies.ResolveAsync(
            await PharmacyFacilityLocator.OfLocationAsync(dbContext, dispense.PharmacyLocationId, cancellationToken),
            cancellationToken);

        var eligibility = await ReturnEligibilityReader.ForDispenseAsync(
            dbContext, request.DispenseId, clock.UtcNow, request.PackagingIntact, cancellationToken);

        var guard = ValidateLines(request, lineContext, returnPolicy, eligibility);
        if (guard is not null)
            return Result.Failure<Guid>(guard);

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == dispense.PharmacyLocationId, cancellationToken);

        if (location is null)
            return Result.Failure<Guid>(Error.Validation("Return.InvalidLocation", "The dispensing pharmacy location no longer exists."));

        var number = await documentNumberGenerator.GenerateAsync("PHRET", cancellationToken);
        var now = clock.UtcNow;

        PharmacyReturn pharmacyReturn;

        try
        {
            pharmacyReturn = PharmacyReturn.Create(
                number, dispense.Id, dispense.PharmacyOrderId, dispense.PatientId, dispense.EncounterId,
                dispense.PharmacyLocationId, pharmacistId, now, request.WitnessUserId, request.ReasonItemId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Return.InvalidRequest", ex.Message));
        }

        await unitOfWork.Repository<PharmacyReturn>().AddAsync(pharmacyReturn, cancellationToken);

        var returnLines = new List<PharmacyReturnLine>();

        foreach (var input in request.Lines)
        {
            var source = lineContext[input.DispenseLineId];

            try
            {
                returnLines.Add(PharmacyReturnLine.Create(
                    pharmacyReturn.Id, input.DispenseLineId, source.MedicationConceptId, source.MedicationProductId,
                    source.InventoryItemId, input.Quantity, input.Disposition, source.StockLotId,
                    input.DispositionReasonItemId, input.Notes));
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("Return.InvalidLine", ex.Message));
            }
        }

        pharmacyReturn.BeginStockCommit();

        foreach (var line in returnLines)
        {
            // What comes back is counted the way it was dispensed; what the ledger takes back is in
            // the item's stock unit (HIS-071), through the same conversion the dispense used.
            var profile = await unitConversions.GetProfileAsync(line.MedicationProductId, cancellationToken);
            if (profile.IsFailure)
                return Result.Failure<Guid>(profile.FirstError);

            var stockQuantity = unitConversions.ToStockUnits(profile.Value, line.Quantity, null);
            if (stockQuantity.IsFailure)
                return Result.Failure<Guid>(stockQuantity.FirstError);

            line.SetStockQuantity(stockQuantity.Value);

            var movement = line.ReturnsToAvailableStock
                ? await stockGateway.ReturnAsync(
                    new StockReturnRequest(
                        line.InventoryItemId, location.WarehouseId, stockQuantity.Value, line.StockSourceKey,
                        ReasonCode: "PHARMACY-RETURN", StockLotId: line.StockLotId, LocationId: location.WarehouseLocationId),
                    cancellationToken)
                // Waste and quarantine never re-enter available stock: the quantity is already off the
                // shelf from the original issue, so what is recorded is the destruction, not a movement
                // back in (spec §28).
                : Result.Success(Guid.Empty);

            if (movement.IsFailure)
                return Result.Failure<Guid>(movement.FirstError);

            if (movement.Value != Guid.Empty)
                line.AttachInventoryTransaction(movement.Value);
        }

        dbContext.PharmacyReturnLines.AddRange(returnLines);

        // Only restocked quantity frees the order to be dispensed again; wasted quantity is gone and
        // the order's remaining amount must still account for it (spec §28).
        var restockedTotal = returnLines.Where(l => l.ReturnsToAvailableStock).Sum(l => l.Quantity);

        if (restockedTotal > 0)
        {
            var order = await dbContext.PharmacyOrders.FirstOrDefaultAsync(o => o.Id == dispense.PharmacyOrderId, cancellationToken);

            if (order is not null)
            {
                try
                {
                    order.ReverseDispensed(restockedTotal, now);
                }
                catch (InvalidOperationException ex)
                {
                    return Result.Failure<Guid>(Error.Conflict("Return.ExceedsDispensed", ex.Message));
                }
            }
        }

        pharmacyReturn.CompleteStockCommit(now);
        pharmacyReturn.SetReturnedBy(request.ReturnedByUserId);

        var registered = await controlledDrugRegistrar.RecordReturnAsync(
            dispense.PharmacyLocationId, returnLines, pharmacistId, request.WitnessUserId, now, cancellationToken,
            request.ReturnedByUserId);

        if (registered.IsFailure)
            return Result.Failure<Guid>(registered.FirstError);

        foreach (var line in returnLines)
        {
            pharmacyReturn.RaiseReturned(
                line.DispenseLineId, line.MedicationConceptId, line.Quantity, line.ReturnsToAvailableStock);

            // The credit, keyed by the charge's own line id (spec §28, §41; HIS-093). Raised for
            // every disposition: the patient did not receive it either way.
            pharmacyReturn.RaiseLineCredited(
                line.DispenseLineId, line.MedicationConceptId, line.MedicationProductId,
                line.InventoryItemId, line.Quantity, line.InventoryTransactionId);

            if (line.Disposition is ReturnDisposition.Waste)
            {
                pharmacyReturn.RaiseWasted(
                    line.DispenseLineId, line.MedicationConceptId, line.Quantity,
                    lineContext[line.DispenseLineId].IsControlled);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(pharmacyReturn.Id);
    }

    private sealed record SourceLine(
        Guid MedicationConceptId,
        Guid MedicationProductId,
        Guid InventoryItemId,
        Guid? StockLotId,
        decimal DispensedQuantity,
        decimal AlreadyReturned,
        bool IsControlled,
        bool IsExpiredOrRecalled);

    private async Task<Result<Dictionary<Guid, SourceLine>>> LoadLineContextAsync(
        RecordPharmacyReturnCommand request, CancellationToken cancellationToken)
    {
        var lineIds = request.Lines.Select(l => l.DispenseLineId).Distinct().ToList();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var rows = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => lineIds.Contains(l.Id) && l.DispenseId == request.DispenseId)
            .Select(l => new
            {
                l.Id,
                l.MedicationConceptId,
                l.MedicationProductId,
                l.InventoryItemId,
                l.StockLotId,
                l.Quantity,
                AlreadyReturned = dbContext.PharmacyReturnLines
                    .Where(r => r.DispenseLineId == l.Id)
                    .Sum(r => (decimal?)r.Quantity) ?? 0m,
                IsControlled = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                    .Select(c => c.IsControlled).FirstOrDefault(),
                Lot = dbContext.StockLots.Where(lot => lot.Id == l.StockLotId)
                    .Select(lot => new { lot.ExpiryDate, lot.IsRecallBlocked }).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        if (rows.Count != lineIds.Count)
        {
            return Result.Failure<Dictionary<Guid, SourceLine>>(Error.Validation(
                "Return.InvalidLine", "One of the selected lines does not belong to this dispense."));
        }

        return Result.Success(rows.ToDictionary(
            r => r.Id,
            r => new SourceLine(
                r.MedicationConceptId,
                r.MedicationProductId,
                r.InventoryItemId,
                r.StockLotId,
                r.Quantity,
                r.AlreadyReturned,
                r.IsControlled,
                (r.Lot?.ExpiryDate is { } expiry && expiry < today) || (r.Lot?.IsRecallBlocked ?? false))));
    }

    private static Error? ValidateLines(
        RecordPharmacyReturnCommand request,
        Dictionary<Guid, SourceLine> context,
        ReturnEligibilityPolicy policy,
        Dictionary<Guid, ReturnEligibilityInputs> eligibility)
    {
        foreach (var input in request.Lines)
        {
            var source = context[input.DispenseLineId];
            var remaining = source.DispensedQuantity - source.AlreadyReturned;

            if (input.Quantity > remaining)
            {
                return Error.Conflict(
                    "Return.ExceedsDispensed",
                    $"Only {remaining} of this line is still outstanding; {input.Quantity} was returned.");
            }

            // The facility's return rules (spec §28; HIS-093): seven questions, not two. A restock the
            // policy refuses is refused here, with every reason -- the medication still comes back, it
            // just becomes waste or quarantine rather than available stock.
            if (input.Disposition is ReturnDisposition.Restock
                && eligibility.TryGetValue(input.DispenseLineId, out var inputs))
            {
                var proposal = ReturnEligibility.Evaluate(inputs, policy);

                if (!proposal.CanRestock)
                {
                    return Error.Conflict(
                        "Return.NotRestockable",
                        "This line cannot go back into available stock. "
                        + string.Join(" ", proposal.Reasons
                            .Where(reason => reason is not ReturnIneligibilityReason.ControlledSubstance)
                            .Select(ReturnEligibility.Describe))
                        + " Record it as waste or quarantine.");
                }
            }

            // Controlled-drug movement needs a second pair of eyes -- that is the whole point of the
            // register (spec §22, §28).
            if (source.IsControlled && request.WitnessUserId is null)
                return Error.Validation("Return.WitnessRequired", "Returning a controlled medication requires a witness.");

            if (input.Disposition is ReturnDisposition.Waste && request.WitnessUserId is null)
                return Error.Validation("Return.WitnessRequired", "Recording waste requires a witness.");
        }

        return null;
    }
}

// ---- Ward delivery ---------------------------------------------------------------------------

public sealed record MarkDispenseDeliveredCommand(Guid DispenseId, Guid ReceivedByUserId, string? Notes = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:dispensing:deliver";

    public string EntityName => "Dispense";

    public string? EntityId => DispenseId.ToString();
}

public sealed class MarkDispenseDeliveredCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<MarkDispenseDeliveredCommand, Result>
{
    public async Task<Result> Handle(MarkDispenseDeliveredCommand request, CancellationToken cancellationToken)
    {
        var dispense = await dbContext.Dispenses.FirstOrDefaultAsync(d => d.Id == request.DispenseId, cancellationToken);

        if (dispense is null)
            return Result.Failure(Error.NotFound("Dispense.NotFound", "The requested dispense does not exist."));

        var receiverExists = await dbContext.AppUsers.AsNoTracking()
            .AnyAsync(u => u.Id == request.ReceivedByUserId, cancellationToken);

        if (!receiverExists)
            return Result.Failure(Error.Validation("Dispense.InvalidReceiver", "The specified receiving user does not exist."));

        try
        {
            dispense.MarkDelivered(request.ReceivedByUserId, clock.UtcNow, request.Notes);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Dispense.NotDeliverable", ex.Message));
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Dispense.InvalidRequest", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
