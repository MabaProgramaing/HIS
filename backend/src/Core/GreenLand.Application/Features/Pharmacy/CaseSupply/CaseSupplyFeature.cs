using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.CaseSupply;

// ---- OR and anaesthesia case supply (spec §14; HIS-126) ------------------------------------------
//
// What a theatre was given for one surgical case, and what came back.
//
// THE ONE THING TO UNDERSTAND BEFORE CHANGING ANYTHING HERE: this is deliberately a SECOND record of
// the same event. AnaesthesiaRecord's timeline already answers "what was given and when" -- that is
// the clinical narrative and it belongs to the anaesthetist. But AnaesthesiaEvent.Dose is a STRING,
// so it cannot be summed, and a variance report built by parsing free text would be confidently
// wrong -- in a report that ends in a controlled-drug register. So the counts here are entered by
// the people doing the count, and the anaesthetic chart is left exactly as it is.
//
// Where the two CAN be compared without arithmetic, they are: a MedicationGiven event for a product
// with no issued line is a presence check, not a sum, and it is surfaced.
//
// Structuring the anaesthetic chart's dose is an EMR change and its own task. Nothing here parses it.

/// <summary>What was given on the chart but never issued to the case (spec §14; HIS-126).</summary>
public sealed record UnissuedAdministrationDto(
    Guid AnaesthesiaEventId,
    Guid? MedicationDefinitionId,
    string Description,
    DateTimeOffset OccurredAt,
    string? Dose,
    string? Route);

public sealed record CaseSupplyLineDto(
    Guid Id,
    Guid MedicationProductId,
    string ProductName,
    Guid MedicationConceptId,
    Guid InventoryItemId,
    Guid? StockLotId,
    string? LotNumber,
    bool IsControlled,
    decimal IssuedQuantity,
    decimal UsedQuantity,
    decimal WastedQuantity,
    decimal ReturnedQuantity,
    decimal Variance,
    bool HasVariance,
    bool IsVarianceExplained,
    string? VarianceReason,
    Guid? VarianceReasonItemId,
    Guid? ControlledRegisterEntryId);

public sealed record CaseSupplyDto(
    Guid Id,
    Guid SurgeryCaseId,
    Guid PharmacyLocationId,
    string LocationName,
    CaseSupplyStatus Status,
    DateTimeOffset OpenedAt,
    Guid OpenedByUserId,
    string OpenedByName,
    DateTimeOffset? ReconciledAt,
    Guid? CountedByUserId,
    string? CountedByName,
    Guid? WitnessUserId,
    string? WitnessName,
    DateTimeOffset? ClosedAt,
    bool HasControlledLine,
    int UnexplainedVarianceCount,
    string? Notes,
    IReadOnlyList<CaseSupplyLineDto> Lines,
    IReadOnlyList<UnissuedAdministrationDto> GivenButNotIssued);

// ---- Commands ---------------------------------------------------------------------------------------

public sealed record OpenCaseSupplyCommand(Guid SurgeryCaseId, Guid PharmacyLocationId, string? Notes = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:case-supply:write";

    public string EntityName => "CaseSupply";

    public string? EntityId => SurgeryCaseId.ToString();
}

public sealed class OpenCaseSupplyCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<OpenCaseSupplyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(OpenCaseSupplyCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var surgeryCase = await dbContext.SurgeryCases.AsNoTracking()
            .Where(c => c.Id == request.SurgeryCaseId)
            .Select(c => new { c.Id, c.Status })
            .FirstOrDefaultAsync(cancellationToken);

        if (surgeryCase is null)
            return Result.Failure<Guid>(Error.NotFound("SurgeryCase.NotFound", "That surgical case does not exist."));

        if (surgeryCase.Status is SurgeryCaseStatus.Cancelled)
        {
            return Result.Failure<Guid>(Error.Validation(
                "CaseSupply.CaseCancelled", "A cancelled case is not supplied."));
        }

        // One supply record per case: two would let the same vial be counted on either and the
        // register would never balance.
        if (await dbContext.CaseSupplies.AsNoTracking()
                .AnyAsync(s => s.SurgeryCaseId == request.SurgeryCaseId && s.Status != CaseSupplyStatus.Cancelled, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Conflict(
                "CaseSupply.AlreadyOpen", "This case already has a supply record."));
        }

        if (!await dbContext.PharmacyLocations.AsNoTracking()
                .AnyAsync(l => l.Id == request.PharmacyLocationId && l.IsActive, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation(
                "CaseSupply.InvalidLocation", "The selected pharmacy location is not active."));
        }

        var supply = Domain.Entities.Pharmacy.CaseSupply.Open(
            request.SurgeryCaseId, request.PharmacyLocationId, clock.UtcNow, userId, request.Notes);

        dbContext.CaseSupplies.Add(supply);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(supply.Id);
    }
}

public sealed record IssueToCaseCommand(
    Guid CaseSupplyId,
    Guid MedicationProductId,
    decimal Quantity,
    Guid? StockLotId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:case-supply:write";

    public string EntityName => "CaseSupply";

    public string? EntityId => CaseSupplyId.ToString();
}

public sealed class IssueToCaseCommandValidator : AbstractValidator<IssueToCaseCommand>
{
    public IssueToCaseCommandValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0);
    }
}

public sealed class IssueToCaseCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<IssueToCaseCommand, Result<Guid>>
{
    /// <summary>
    /// Appending a child row does not make EF write the parent, so the parent's <c>RowVersion</c> never
    /// rotates and there is nothing for the optimistic token to compare (HIS-128 pinned this; HIS-159
    /// closes it). The aggregate's own status check runs against <b>the state this writer loaded</b>,
    /// not the state on disk, so a writer holding an open parent could append to one somebody else had
    /// already closed.
    ///
    /// <para>
    /// <b>Why this is a conditional touch and not a token rotation.</b> Marking the parent modified would
    /// rotate its token on every insert — and then two runners appending two <em>different</em> lines
    /// would conflict, which is the wrong answer: those are two legitimate lines, not a lost edit. This
    /// instead issues one <c>UPDATE</c> against the parent <b>predicated on the state that makes the
    /// append legal</b>. Two appenders both match and both succeed; an appender whose parent has moved on
    /// matches nothing and is refused. It is the difference between "has anyone touched this row" and
    /// "is this row still something I may append to", and only the second is the question being asked.
    /// </para>
    /// </summary>
    private const string StillAppendable = "the parent must still be Open when the line lands";


    public async Task<Result<Guid>> Handle(IssueToCaseCommand request, CancellationToken cancellationToken)
    {
        var supply = await dbContext.CaseSupplies
            .Include(s => s.Lines)
            .FirstOrDefaultAsync(s => s.Id == request.CaseSupplyId, cancellationToken);

        if (supply is null)
            return Result.Failure<Guid>(Error.NotFound("CaseSupply.NotFound", "That case supply record no longer exists."));

        var product = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => p.Id == request.MedicationProductId)
            .Select(p => new { p.Id, p.MedicationConceptId, p.InventoryItemId })
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
            return Result.Failure<Guid>(Error.NotFound("MedicationProduct.NotFound", "That product does not exist."));

        // Whether it is controlled is copied onto the line at issue, because that is what governs
        // this record: a concept reclassified next year must not change how last year's case was
        // counted.
        var isControlled = await dbContext.MedicationConcepts.AsNoTracking()
            .AnyAsync(c => c.Id == product.MedicationConceptId && c.IsControlled, cancellationToken);

        string? lot = null;

        if (request.StockLotId is { } lotId)
        {
            var named = await dbContext.StockLots.AsNoTracking()
                .Where(l => l.Id == lotId)
                .Select(l => new { l.LotNumber, l.ItemId })
                .FirstOrDefaultAsync(cancellationToken);

            // The lot is what a controlled line is counted and registered against, so it has to be a
            // lot of this product's stock item: a lot of something else would put the count, and the
            // register entry, on the wrong batch.
            if (named is null || named.ItemId != product.InventoryItemId)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "CaseSupply.LotNotOfProduct", "That lot is not a lot of the product being issued."));
            }

            lot = named.LotNumber;
        }

        var existingIds = supply.Lines.Select(l => l.Id).ToHashSet();

        CaseSupplyLine line;

        try
        {
            line = supply.Issue(
                product.Id, product.MedicationConceptId, product.InventoryItemId,
                request.Quantity, isControlled, request.StockLotId, lot);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("CaseSupply.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("CaseSupply.WrongStatus", ex.Message));
        }

        // Only a genuinely new line is added to its own set; a second trip for the same product
        // updated an existing one. A child handed to a tracked parent is inferred Modified, and the
        // insert becomes an UPDATE of a row that was never written (HIS-104).
        if (!existingIds.Contains(line.Id))
            dbContext.CaseSupplyLines.Add(line);

        return await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                // The parent is touched here, conditionally on still being Open -- see the note on
                // StillAppendable below for why this is not a plain token rotation.
                var stillOpen = await dbContext.CaseSupplies
                    .Where(s => s.Id == request.CaseSupplyId && s.Status == CaseSupplyStatus.Open)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow), token);

                if (stillOpen == 0)
                {
                    return Result.Failure<Guid>(Error.Conflict(
                        "CaseSupply.WrongStatus",
                        "That case supply record was closed by someone else while this line was being added."));
                }

                await unitOfWork.SaveChangesAsync(token);

                return Result.Success(line.Id);
            },
            cancellationToken);
    }
}

public sealed record AccountForCaseLineCommand(
    Guid CaseSupplyId,
    Guid LineId,
    decimal Used,
    decimal Wasted,
    decimal Returned,
    string? VarianceReason = null,
    Guid? VarianceReasonItemId = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:case-supply:count";

    public string EntityName => "CaseSupply";

    public string? EntityId => CaseSupplyId.ToString();
}

public sealed class AccountForCaseLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AccountForCaseLineCommand, Result>
{
    public async Task<Result> Handle(AccountForCaseLineCommand request, CancellationToken cancellationToken)
    {
        var supply = await dbContext.CaseSupplies
            .Include(s => s.Lines)
            .FirstOrDefaultAsync(s => s.Id == request.CaseSupplyId, cancellationToken);

        if (supply is null)
            return Result.Failure(Error.NotFound("CaseSupply.NotFound", "That case supply record no longer exists."));

        if (supply.Status is CaseSupplyStatus.Closed or CaseSupplyStatus.Cancelled)
        {
            return Result.Failure(Error.Conflict(
                "CaseSupply.WrongStatus", $"A '{supply.Status}' case supply record cannot be counted again."));
        }

        var line = supply.Lines.FirstOrDefault(l => l.Id == request.LineId);

        if (line is null)
            return Result.Failure(Error.NotFound("CaseSupply.LineNotFound", "That line is not on this record."));

        try
        {
            line.Account(request.Used, request.Wasted, request.Returned);

            if (line.HasVariance && (request.VarianceReason is not null || request.VarianceReasonItemId is not null))
                line.ExplainVariance(request.VarianceReason, request.VarianceReasonItemId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("CaseSupply.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CaseSupply.NothingToExplain", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record ReconcileCaseSupplyCommand(Guid CaseSupplyId, Guid? CountedByUserId = null, Guid? WitnessUserId = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:case-supply:count";

    public string EntityName => "CaseSupply";

    public string? EntityId => CaseSupplyId.ToString();

    public string? Summary => "Case supply counted back";
}

public sealed class ReconcileCaseSupplyCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<ReconcileCaseSupplyCommand, Result>
{
    public async Task<Result> Handle(ReconcileCaseSupplyCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var supply = await dbContext.CaseSupplies
            .Include(s => s.Lines)
            .FirstOrDefaultAsync(s => s.Id == request.CaseSupplyId, cancellationToken);

        if (supply is null)
            return Result.Failure(Error.NotFound("CaseSupply.NotFound", "That case supply record no longer exists."));

        try
        {
            supply.Reconcile(clock.UtcNow, userId, request.CountedByUserId, request.WitnessUserId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("CaseSupply.WitnessRequired", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CaseSupply.WrongStatus", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

/// <summary>
/// Closes the case supply record and writes the controlled lines to the register (spec §14; HIS-126).
///
/// <para>
/// Refuses while any variance is unexplained — a case that closes with medicine unaccounted for is
/// exactly what this record exists to prevent, and for a controlled line it is what the register
/// exists to prevent.
/// </para>
/// </summary>
public sealed record CloseCaseSupplyCommand(Guid CaseSupplyId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:case-supply:count";

    public string EntityName => "CaseSupply";

    public string? EntityId => CaseSupplyId.ToString();

    public string? Summary => "Case supply closed";
}

public sealed class CloseCaseSupplyCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<CloseCaseSupplyCommand, Result>
{
    public async Task<Result> Handle(CloseCaseSupplyCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var supply = await dbContext.CaseSupplies
            .Include(s => s.Lines)
            .FirstOrDefaultAsync(s => s.Id == request.CaseSupplyId, cancellationToken);

        if (supply is null)
            return Result.Failure(Error.NotFound("CaseSupply.NotFound", "That case supply record no longer exists."));

        try
        {
            supply.Close(clock.UtcNow, userId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("CaseSupply.Unreconciled", ex.Message));
        }

        // The controlled half, through HIS-090's existing register: the anaesthetist is the counter
        // and the witness is the second signature. No third attestation shape.
        foreach (var line in supply.Lines.Where(l => l.IsControlled && l.ControlledRegisterEntryId is null))
        {
            // Used and wasted both left the hospital's stock; returned came back and is not a
            // register movement here -- it re-enters through the ordinary return path.
            var consumed = line.UsedQuantity + line.WastedQuantity;

            if (consumed <= 0m)
                continue;

            ControlledDrugRegisterEntry entry;

            try
            {
                entry = ControlledDrugRegisterEntry.Create(
                    supply.PharmacyLocationId,
                    line.MedicationConceptId,
                    line.MedicationProductId,
                    ControlledRegisterEntryType.IssueToPatient,
                    consumed,
                    clock.UtcNow,
                    supply.CountedByUserId ?? userId,
                    line.StockLotId,
                    witnessUserId: supply.WitnessUserId,
                    reasonItemId: line.VarianceReasonItemId,
                    notes: $"Theatre case {supply.SurgeryCaseId}: used {line.UsedQuantity}, wasted {line.WastedQuantity}.");
            }
            catch (ArgumentException ex)
            {
                return Result.Failure(Error.Validation("ControlledRegister.Invalid", ex.Message));
            }

            dbContext.ControlledDrugRegisterEntries.Add(entry);
            line.AttachRegisterEntry(entry.Id);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Reading ------------------------------------------------------------------------------------------

public sealed record CaseSupplyQuery(Guid SurgeryCaseId)
    : IQuery<Result<CaseSupplyDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:case-supply:read";
}

public sealed class CaseSupplyQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<CaseSupplyQuery, Result<CaseSupplyDto>>
{
    public async Task<Result<CaseSupplyDto>> Handle(CaseSupplyQuery request, CancellationToken cancellationToken)
    {
        var supply = await dbContext.CaseSupplies.AsNoTracking()
            .Include(s => s.Lines)
            .Where(s => s.SurgeryCaseId == request.SurgeryCaseId && s.Status != CaseSupplyStatus.Cancelled)
            .FirstOrDefaultAsync(cancellationToken);

        if (supply is null)
            return Result.Failure<CaseSupplyDto>(Error.NotFound("CaseSupply.NotFound", "This case has no supply record."));

        var locationName = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.Id == supply.PharmacyLocationId)
            .Select(l => l.NameEn)
            .FirstOrDefaultAsync(cancellationToken);

        var userIds = new[] { supply.OpenedByUserId }
            .Concat(new[] { supply.CountedByUserId, supply.WitnessUserId }.OfType<Guid>())
            .Distinct()
            .ToList();

        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => $"{u.Name.FirstName} {u.Name.LastName}".Trim(), cancellationToken);

        var productIds = supply.Lines.Select(l => l.MedicationProductId).Distinct().ToList();

        var products = await dbContext.MedicationProducts.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.BrandNameEn, cancellationToken);

        var givenButNotIssued = await GivenButNotIssuedAsync(dbContext, supply, cancellationToken);

        return Result.Success(new CaseSupplyDto(
            supply.Id,
            supply.SurgeryCaseId,
            supply.PharmacyLocationId,
            locationName ?? string.Empty,
            supply.Status,
            supply.OpenedAt,
            supply.OpenedByUserId,
            users.GetValueOrDefault(supply.OpenedByUserId) ?? string.Empty,
            supply.ReconciledAt,
            supply.CountedByUserId,
            supply.CountedByUserId is { } counted ? users.GetValueOrDefault(counted) : null,
            supply.WitnessUserId,
            supply.WitnessUserId is { } witness ? users.GetValueOrDefault(witness) : null,
            supply.ClosedAt,
            supply.HasControlledLine,
            supply.UnexplainedVariances.Count,
            supply.Notes,
            supply.Lines
                .Select(l => new CaseSupplyLineDto(
                    l.Id,
                    l.MedicationProductId,
                    products.GetValueOrDefault(l.MedicationProductId) ?? string.Empty,
                    l.MedicationConceptId,
                    l.InventoryItemId,
                    l.StockLotId,
                    l.LotNumber,
                    l.IsControlled,
                    l.IssuedQuantity,
                    l.UsedQuantity,
                    l.WastedQuantity,
                    l.ReturnedQuantity,
                    l.Variance,
                    l.HasVariance,
                    l.IsVarianceExplained,
                    l.VarianceReason,
                    l.VarianceReasonItemId,
                    l.ControlledRegisterEntryId))
                .ToList(),
            givenButNotIssued));
    }

    /// <summary>
    /// Medicines the anaesthetic chart records as given that were never issued to this case
    /// (spec §14; HIS-126).
    ///
    /// <para>
    /// <b>A presence check, not a sum.</b> It compares which medicines appear on each side and
    /// nothing else — <c>AnaesthesiaEvent.Dose</c> is free text and is never parsed, because a
    /// variance built on parsed prose would be confidently wrong in a record that ends in a
    /// controlled-drug register. What this catches is the real and common case: something was given
    /// that the pharmacy never sent, so it came from somewhere nobody has accounted for.
    /// </para>
    /// </summary>
    internal static async Task<List<UnissuedAdministrationDto>> GivenButNotIssuedAsync(
        IApplicationDbContext dbContext,
        Domain.Entities.Pharmacy.CaseSupply supply,
        CancellationToken cancellationToken)
    {
        var recordIds = await dbContext.AnaesthesiaRecords.AsNoTracking()
            .Where(r => r.SurgeryCaseId == supply.SurgeryCaseId)
            .Select(r => r.Id)
            .ToListAsync(cancellationToken);

        if (recordIds.Count == 0)
            return [];

        var given = await dbContext.AnaesthesiaEvents.AsNoTracking()
            .Where(e => recordIds.Contains(e.AnaesthesiaRecordId) && e.EventType == AnaesthesiaEventType.MedicationGiven)
            .Select(e => new { e.Id, e.MedicationDefinitionId, e.Description, e.OccurredAt, e.Dose, e.Route })
            .ToListAsync(cancellationToken);

        if (given.Count == 0)
            return [];

        // The chart names a MedicationDefinition; the supply record names a MedicationProduct. The
        // concept is what the two have in common.
        var definitionIds = given.Select(g => g.MedicationDefinitionId).OfType<Guid>().Distinct().ToList();

        var conceptByDefinition = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => c.MedicationDefinitionId != null && definitionIds.Contains(c.MedicationDefinitionId!.Value))
            .Select(c => new { c.Id, DefinitionId = c.MedicationDefinitionId!.Value })
            .ToDictionaryAsync(c => c.DefinitionId, c => c.Id, cancellationToken);

        var issuedConcepts = supply.Lines.Select(l => l.MedicationConceptId).ToHashSet();

        return given
            .Where(g => g.MedicationDefinitionId is not { } definitionId
                        || !conceptByDefinition.TryGetValue(definitionId, out var conceptId)
                        || !issuedConcepts.Contains(conceptId))
            .Select(g => new UnissuedAdministrationDto(
                g.Id, g.MedicationDefinitionId, g.Description, g.OccurredAt, g.Dose, g.Route))
            .ToList();
    }
}
