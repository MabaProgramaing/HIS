using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Recalls;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record RecallFollowUpDto(
    Guid Id,
    Guid ProductRecallId,
    Guid StockLotId,
    string? LotNumber,
    Guid? DispenseLineId,
    string? DispenseNumber,
    Guid? CompoundedPreparationId,
    string? BatchNumber,
    Guid? MedicationKitId,
    string? KitCode,
    Guid? FloorStockReplenishmentLineId,
    RecallExposureKind ExposureKind,
    Guid? WardId,
    string? WardName,
    Guid? PatientId,
    string? PatientName,
    string? PatientMrn,
    Guid? PharmacyLocationId,
    string? PharmacyLocationName,
    string MedicationName,
    decimal Quantity,
    decimal RetrievedQuantity,
    decimal UnaccountedQuantity,
    DateTimeOffset? DispensedAt,
    RecallFollowUpStatus Status,
    DateTimeOffset? AcknowledgedAt,
    string? PatientContactReference,
    string? EvidenceReference,
    Guid? AttachmentId,
    string? Notes,
    Guid? ResolvedByUserId,
    string? ResolvedByName,
    DateTimeOffset? ResolvedAt,
    bool IsClosed);

/// <summary>
/// Whether a recall can honestly be closed on the pharmacy side (spec §39: closure requires
/// reconciliation of distributed quantities). Reported rather than enforced here, because the recall
/// record itself belongs to Inventory.
/// </summary>
public sealed record RecallReconciliationDto(
    Guid ProductRecallId,
    int TotalFollowUps,
    int OpenFollowUps,
    decimal QuantityDistributed,
    decimal QuantityReturned,
    decimal QuantityDestroyed,
    decimal QuantityNotRetrievable,
    /// <summary>What the recall said to block, from the Inventory record.</summary>
    decimal QuantityBlocked,
    /// <summary>What pharmacy actually found and took off the shelf (HIS-096).</summary>
    decimal QuantityQuarantined,
    /// <summary>Blocked less quarantined. Not a bar to closure, but a number the closure note explains.</summary>
    decimal QuarantineShortfall,
    /// <summary>What left the pharmacy and nobody has accounted for. This is what bars closure.</summary>
    decimal QuantityUnaccounted,
    bool CanClose,
    bool IsReconciled);

// ---- Reading -----------------------------------------------------------------------------------

public sealed record ListRecallFollowUpsQuery(Guid ProductRecallId, bool OpenOnly = false)
    : IQuery<Result<IReadOnlyList<RecallFollowUpDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:recalls:read";
}

internal static class RecallFollowUpReader
{
    internal static async Task<List<RecallFollowUpDto>> BuildAsync(
        IApplicationDbContext dbContext, IQueryable<RecallFollowUp> query, CancellationToken cancellationToken)
    {
        var followUps = await query.ToListAsync(cancellationToken);

        if (followUps.Count == 0)
            return [];

        var lotIds = followUps.Select(f => f.StockLotId).Distinct().ToList();
        var lotNumbers = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.LotNumber, cancellationToken);

        var lineIds = followUps.Where(f => f.DispenseLineId is not null)
            .Select(f => f.DispenseLineId!.Value).Distinct().ToList();

        var lines = lineIds.Count == 0
            ? []
            : await dbContext.DispenseLines.AsNoTracking()
                .Where(l => lineIds.Contains(l.Id))
                .Select(l => new
                {
                    l.Id,
                    l.DispenseId,
                    MedicationName = dbContext.MedicationConcepts.Where(c => c.Id == l.MedicationConceptId)
                        .Select(c => c.GenericNameEn).FirstOrDefault(),
                })
                .ToListAsync(cancellationToken);

        var dispenseIds = lines.Select(l => l.DispenseId).Distinct().ToList();
        var dispenses = dispenseIds.Count == 0
            ? []
            : await dbContext.Dispenses.AsNoTracking()
                .Where(d => dispenseIds.Contains(d.Id))
                .Select(d => new { d.Id, d.Number, d.PharmacyLocationId, d.FinalizedAt })
                .ToListAsync(cancellationToken);

        var kitIds = followUps.Where(f => f.MedicationKitId is not null)
            .Select(f => f.MedicationKitId!.Value).Distinct().ToList();

        var kits = kitIds.Count == 0
            ? []
            : await dbContext.MedicationKits.AsNoTracking()
                .Where(k => kitIds.Contains(k.Id))
                .ToDictionaryAsync(k => k.Id, k => k.Code, cancellationToken);

        var wardIds = followUps.Where(f => f.WardId is not null)
            .Select(f => f.WardId!.Value).Distinct().ToList();

        var wards = wardIds.Count == 0
            ? []
            : await dbContext.Wards.AsNoTracking()
                .Where(w => wardIds.Contains(w.Id))
                .ToDictionaryAsync(w => w.Id, w => w.NameEn, cancellationToken);

        var preparationIds = followUps.Where(f => f.CompoundedPreparationId is not null)
            .Select(f => f.CompoundedPreparationId!.Value).Distinct().ToList();

        var preparations = preparationIds.Count == 0
            ? []
            : await dbContext.CompoundedPreparations.AsNoTracking()
                .Where(p => preparationIds.Contains(p.Id))
                .Select(p => new { p.Id, p.BatchNumber, p.PharmacyLocationId, p.PreparedAt })
                .ToListAsync(cancellationToken);

        var locationIds = dispenses.Select(d => d.PharmacyLocationId)
            .Concat(preparations.Select(p => p.PharmacyLocationId))
            .Distinct().ToList();

        var locations = locationIds.Count == 0
            ? []
            : await dbContext.PharmacyLocations.AsNoTracking()
                .Where(l => locationIds.Contains(l.Id))
                .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var patientIds = followUps.Where(f => f.PatientId is not null)
            .Select(f => f.PatientId!.Value).Distinct().ToList();

        var patients = patientIds.Count == 0
            ? []
            : await dbContext.Patients.AsNoTracking()
                .Where(p => patientIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Mrn, p.Name.FirstName, p.Name.LastName })
                .ToDictionaryAsync(p => p.Id, p => new { p.Mrn, Name = $"{p.FirstName} {p.LastName}" }, cancellationToken);

        var userIds = followUps.Where(f => f.ResolvedByUserId is not null)
            .Select(f => f.ResolvedByUserId!.Value).Distinct().ToList();

        var users = userIds.Count == 0
            ? []
            : await dbContext.AppUsers.AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Name.FirstName, u.Name.LastName })
                .ToDictionaryAsync(u => u.Id, u => $"{u.FirstName} {u.LastName}", cancellationToken);

        return followUps.Select(followUp =>
        {
            var line = followUp.DispenseLineId is { } lineId ? lines.FirstOrDefault(l => l.Id == lineId) : null;
            var dispense = line is null ? null : dispenses.FirstOrDefault(d => d.Id == line.DispenseId);
            var preparation = followUp.CompoundedPreparationId is { } preparationId
                ? preparations.FirstOrDefault(p => p.Id == preparationId)
                : null;

            var patient = followUp.PatientId is { } patientId ? patients.GetValueOrDefault(patientId) : null;
            var locationId = dispense?.PharmacyLocationId ?? preparation?.PharmacyLocationId;

            return new RecallFollowUpDto(
                followUp.Id,
                followUp.ProductRecallId,
                followUp.StockLotId,
                lotNumbers.GetValueOrDefault(followUp.StockLotId),
                followUp.DispenseLineId,
                dispense?.Number,
                followUp.CompoundedPreparationId,
                preparation?.BatchNumber,
                followUp.MedicationKitId,
                followUp.MedicationKitId is { } kitId ? kits.GetValueOrDefault(kitId) : null,
                followUp.FloorStockReplenishmentLineId,
                followUp.ExposureKind,
                followUp.WardId,
                followUp.WardId is { } wardId ? wards.GetValueOrDefault(wardId) : null,
                followUp.PatientId,
                patient?.Name,
                patient?.Mrn,
                locationId,
                locationId is { } id ? locations.GetValueOrDefault(id) : null,
                line?.MedicationName ?? string.Empty,
                followUp.Quantity,
                followUp.RetrievedQuantity,
                followUp.UnaccountedQuantity,
                dispense?.FinalizedAt ?? preparation?.PreparedAt,
                followUp.Status,
                followUp.AcknowledgedAt,
                followUp.PatientContactReference,
                followUp.EvidenceReference,
                followUp.AttachmentId,
                followUp.Notes,
                followUp.ResolvedByUserId,
                followUp.ResolvedByUserId is { } resolver ? users.GetValueOrDefault(resolver) : null,
                followUp.ResolvedAt,
                followUp.IsClosed);
        }).ToList();
    }
}

public sealed class ListRecallFollowUpsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRecallFollowUpsQuery, Result<IReadOnlyList<RecallFollowUpDto>>>
{
    public async Task<Result<IReadOnlyList<RecallFollowUpDto>>> Handle(
        ListRecallFollowUpsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RecallFollowUps.AsNoTracking()
            .Where(f => f.ProductRecallId == request.ProductRecallId);

        if (request.OpenOnly)
        {
            query = query.Where(f => f.Status != RecallFollowUpStatus.Returned
                                     && f.Status != RecallFollowUpStatus.Destroyed
                                     && f.Status != RecallFollowUpStatus.NotRetrievable);
        }

        var rows = await RecallFollowUpReader.BuildAsync(dbContext, query, cancellationToken);

        // Open work first, then the newest distribution: sorted after materializing because SQLite
        // cannot ORDER BY a DateTimeOffset.
        var sorted = rows
            .OrderBy(r => r.IsClosed)
            .ThenByDescending(r => r.DispensedAt ?? DateTimeOffset.MinValue)
            .ToList();

        return Result.Success<IReadOnlyList<RecallFollowUpDto>>(sorted);
    }
}

public sealed record GetRecallReconciliationQuery(Guid ProductRecallId)
    : IQuery<Result<RecallReconciliationDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:recalls:read";
}

public sealed class GetRecallReconciliationQueryHandler(RecallReconciliationReader reader)
    : IRequestHandler<GetRecallReconciliationQuery, Result<RecallReconciliationDto>>
{
    public async Task<Result<RecallReconciliationDto>> Handle(
        GetRecallReconciliationQuery request, CancellationToken cancellationToken) =>
        Result.Success(await reader.ReadAsync(request.ProductRecallId, cancellationToken));
}

/// <summary>
/// The one derivation of "can this recall honestly be closed" (HIS-158).
///
/// <para>
/// <b>Why this was extracted.</b> The numbers were computed here and the recall record lives in
/// Inventory, so <c>QuantityUnaccounted</c> — documented as <i>"This is what bars closure"</i> — was
/// produced by one module and <b>never asked for by the other</b>.
/// <c>CloseProductRecallCommandHandler</c> called <c>recall.Close(...)</c>, which is a lifecycle guard
/// (is this recall in a closable state), not an accounting one.
/// </para>
///
/// <para>
/// <b>The contradiction that removed:</b> a closed recall and its open follow-ups were <b>both true and
/// they contradicted each other</b> — the record said the recall had run its course while doses were
/// still unchased. Closure is now refused, or overridden with a recorded reason.
/// </para>
///
/// <para>
/// A reader rather than a cross-module <c>ISender</c> call on purpose: sending
/// <see cref="GetRecallReconciliationQuery"/> would put <c>pharmacy:recalls:read</c> in front of an
/// inventory user closing an inventory record, so closure would fail for the wrong reason. Same shape as
/// <c>UnpostedInventoryMovementReader</c> (HIS-156).
/// </para>
/// </summary>
public sealed class RecallReconciliationReader(IApplicationDbContext dbContext)
{
    public async Task<RecallReconciliationDto> ReadAsync(Guid productRecallId, CancellationToken cancellationToken)
    {
        var followUps = await dbContext.RecallFollowUps.AsNoTracking()
            .Where(f => f.ProductRecallId == productRecallId)
            .Select(f => new { f.Status, f.Quantity, f.RetrievedQuantity })
            .ToListAsync(cancellationToken);

        var lots = await dbContext.ProductRecallLots.AsNoTracking()
            .Where(l => l.ProductRecallId == productRecallId)
            .Select(l => new { l.QuantityBlocked, l.QuantityQuarantined })
            .ToListAsync(cancellationToken);

        var open = followUps.Count(f => f.Status is not (RecallFollowUpStatus.Returned
            or RecallFollowUpStatus.Destroyed
            or RecallFollowUpStatus.NotRetrievable));

        var distributed = followUps.Sum(f => f.Quantity);

        // Returned and destroyed count what actually came back, not what went out: a ward that sends
        // four of six back has accounted for four, and the other two are still unaccounted.
        var returned = followUps.Where(f => f.Status is RecallFollowUpStatus.Returned).Sum(f => f.RetrievedQuantity);
        var destroyed = followUps.Where(f => f.Status is RecallFollowUpStatus.Destroyed).Sum(f => f.RetrievedQuantity);

        // Not retrievable is accounted for by the explanation the entity already demands.
        var notRetrievable = followUps.Where(f => f.Status is RecallFollowUpStatus.NotRetrievable).Sum(f => f.Quantity);

        var blocked = lots.Sum(l => l.QuantityBlocked);
        var quarantined = lots.Sum(l => l.QuantityQuarantined);
        var unaccounted = RecallClosureRules.Unaccounted(distributed, returned, destroyed, notRetrievable);

        return new RecallReconciliationDto(
            productRecallId,
            followUps.Count,
            open,
            distributed,
            returned,
            destroyed,
            notRetrievable,
            blocked,
            quarantined,
            RecallClosureRules.QuarantineShortfall(blocked, quarantined),
            unaccounted,
            RecallClosureRules.CanClose(open, unaccounted),
            open == 0);
    }
}

// ---- Building the chase list ---------------------------------------------------------------------

/// <summary>
/// Works out who already received the recalled lots and opens a follow-up for each (spec §39).
///
/// Inventory owns the recall and has already blocked what is still on the shelf; this reaches what
/// left. It is idempotent by construction — a follow-up is unique per recall and per thing chased — so
/// re-running it after more of the lot is dispensed adds the new rows without disturbing work already
/// done.
/// </summary>
public sealed record GenerateRecallFollowUpsCommand(Guid ProductRecallId)
    : ICommand<Result<int>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:recalls:manage";

    public string EntityName => "RecallFollowUp";

    public string? EntityId => ProductRecallId.ToString();
}

public sealed class GenerateRecallFollowUpsCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<GenerateRecallFollowUpsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(GenerateRecallFollowUpsCommand request, CancellationToken cancellationToken)
    {
        var recall = await dbContext.ProductRecalls.AsNoTracking()
            .Include(r => r.Lots)
            .FirstOrDefaultAsync(r => r.Id == request.ProductRecallId, cancellationToken);

        if (recall is null)
            return Result.Failure<int>(Error.NotFound("Recall.NotFound", "The requested recall does not exist."));

        var lotIds = recall.Lots.Select(l => l.StockLotId).Distinct().ToList();

        if (lotIds.Count == 0)
        {
            return Result.Failure<int>(Error.Conflict(
                "Recall.NoLots", "This recall names no lots yet, so there is nothing to trace."));
        }

        // Keyed on the line AND the lot, not the line alone (HIS-106): one dispense line can draw on
        // two recalled lots, and that is two exposures to chase, not one already-seen line.
        var existingLineLots = await dbContext.RecallFollowUps.AsNoTracking()
            .Where(f => f.ProductRecallId == recall.Id && f.DispenseLineId != null)
            .Select(f => new { LineId = f.DispenseLineId!.Value, f.StockLotId })
            .ToListAsync(cancellationToken);

        var seenLineLots = existingLineLots
            .Select(x => (x.LineId, x.StockLotId))
            .ToHashSet();

        var existingPreparationIds = await dbContext.RecallFollowUps.AsNoTracking()
            .Where(f => f.ProductRecallId == recall.Id && f.CompoundedPreparationId != null)
            .Select(f => f.CompoundedPreparationId!.Value)
            .ToListAsync(cancellationToken);

        var existingKitIds = await dbContext.RecallFollowUps.AsNoTracking()
            .Where(f => f.ProductRecallId == recall.Id && f.MedicationKitId != null)
            .Select(f => f.MedicationKitId!.Value)
            .ToListAsync(cancellationToken);

        var existingFloorStockLineIds = await dbContext.RecallFollowUps.AsNoTracking()
            .Where(f => f.ProductRecallId == recall.Id && f.FloorStockReplenishmentLineId != null)
            .Select(f => f.FloorStockReplenishmentLineId!.Value)
            .ToListAsync(cancellationToken);

        // Dispensed doses, read through the ALLOCATIONS rather than the line's own lot column
        // (HIS-106). A line that drew 20 from the recalled lot and 10 from another keeps only the
        // primary lot on itself, so a recall on the second lot would have found nothing here, and a
        // recall on the first would have claimed all 30 doses were exposed. Both are wrong in ways
        // nobody would notice until somebody tried to retrieve the stock.
        var allocated = await dbContext.DispenseLineLotAllocations.AsNoTracking()
            .Where(a => lotIds.Contains(a.StockLotId))
            .Select(a => new
            {
                LineId = a.DispenseLineId,
                a.StockLotId,
                AllocatedQuantity = a.Quantity,
                Line = dbContext.DispenseLines.Where(l => l.Id == a.DispenseLineId)
                    .Select(l => new { l.Quantity, l.StockQuantity, l.DispenseId })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var dispenseIds = allocated.Where(a => a.Line != null).Select(a => a.Line!.DispenseId).Distinct().ToList();

        var patientByDispense = dispenseIds.Count == 0
            ? []
            : await dbContext.Dispenses.AsNoTracking()
                .Where(d => dispenseIds.Contains(d.Id))
                .Select(d => new { d.Id, d.PatientId })
                .ToDictionaryAsync(d => d.Id, d => (Guid?)d.PatientId, cancellationToken);

        var lines = allocated
            .Where(a => a.Line != null && !seenLineLots.Contains((a.LineId, a.StockLotId)))
            .Select(a => new
            {
                Id = a.LineId,
                a.StockLotId,
                // The exposure is this lot's share expressed in the units the line was dispensed in.
                // For a single-lot line the allocation is the whole stock quantity, so this is exactly
                // the line quantity and nothing changes.
                Quantity = a.Line!.StockQuantity is { } stock && stock > 0
                    ? Math.Round(a.Line.Quantity * (a.AllocatedQuantity / stock), 4)
                    : a.Line.Quantity,
                PatientId = patientByDispense.GetValueOrDefault(a.Line.DispenseId),
            })
            .ToList();

        // The ward the patient was on: a recall is chased ward by ward, because the person who can
        // walk to the cupboard is a charge nurse and not a pharmacist.
        var dispensePatientIds = lines.Where(l => l.PatientId is not null).Select(l => l.PatientId!.Value).Distinct().ToList();

        var wardByPatient = dispensePatientIds.Count == 0
            ? []
            : await dbContext.Admissions.AsNoTracking()
                .Where(a => dispensePatientIds.Contains(a.PatientId) && a.Status == AdmissionStatus.Active)
                .Select(a => new { a.PatientId, a.WardId })
                .ToDictionaryAsync(a => a.PatientId, a => (Guid?)a.WardId, cancellationToken);

        // Kits on wards still holding the lot (HIS-079). A sealed kit is the easiest exposure to
        // miss and the easiest to retrieve, which is exactly why it belongs on the list.
        var kitComponents = await dbContext.MedicationKitComponents.AsNoTracking()
            .Where(c => c.StockLotId != null && lotIds.Contains(c.StockLotId.Value))
            .Select(c => new
            {
                c.KitInstanceId,
                StockLotId = c.StockLotId!.Value,
                Remaining = c.Quantity - c.UsedQuantity - c.ReturnedQuantity,
                WardId = dbContext.MedicationKits.Where(k => k.Id == c.KitInstanceId).Select(k => k.WardId).FirstOrDefault(),
                PatientId = dbContext.MedicationKits.Where(k => k.Id == c.KitInstanceId).Select(k => k.PatientId).FirstOrDefault(),
            })
            .Where(c => !existingKitIds.Contains(c.KitInstanceId))
            .ToListAsync(cancellationToken);

        // Floor stock sent to a ward (HIS-078): nobody signed for it patient by patient, so the ward
        // is the whole of the traceability and the quantity is what was sent.
        var floorStockLines = await dbContext.FloorStockReplenishmentLines.AsNoTracking()
            .Where(l => l.StockLotId != null && lotIds.Contains(l.StockLotId.Value) && !existingFloorStockLineIds.Contains(l.Id))
            .Select(l => new
            {
                l.Id,
                StockLotId = l.StockLotId!.Value,
                l.RequestedQuantity,
                WardId = dbContext.FloorStockReplenishments
                    .Where(r => r.Id == l.FloorStockReplenishmentId).Select(r => (Guid?)r.WardId).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        // Compounded batches: a recalled ingredient reaches the patient through the preparation it went
        // into, which is why the ingredient use is indexed by lot too.
        var uses = await dbContext.CompoundingIngredientUses.AsNoTracking()
            .Where(u => u.StockLotId != null && lotIds.Contains(u.StockLotId.Value))
            .Select(u => new
            {
                u.CompoundedPreparationId,
                StockLotId = u.StockLotId!.Value,
                u.Quantity,
                PatientId = dbContext.CompoundedPreparations.Where(p => p.Id == u.CompoundedPreparationId)
                    .Select(p => p.PatientId).FirstOrDefault(),
            })
            .Where(u => !existingPreparationIds.Contains(u.CompoundedPreparationId))
            .ToListAsync(cancellationToken);

        var created = 0;

        foreach (var line in lines)
        {
            dbContext.RecallFollowUps.Add(RecallFollowUp.ForDispenseLine(
                recall.Id, line.StockLotId, line.Id, line.Quantity, line.PatientId,
                line.PatientId is { } patientId ? wardByPatient.GetValueOrDefault(patientId) : null));

            created++;
        }

        foreach (var component in kitComponents.Where(c => c.Remaining > 0).DistinctBy(c => c.KitInstanceId))
        {
            dbContext.RecallFollowUps.Add(RecallFollowUp.ForKit(
                recall.Id, component.StockLotId, component.KitInstanceId, component.Remaining,
                component.WardId, component.PatientId));

            created++;
        }

        foreach (var floorStock in floorStockLines.Where(l => l.RequestedQuantity > 0))
        {
            dbContext.RecallFollowUps.Add(RecallFollowUp.ForFloorStock(
                recall.Id, floorStock.StockLotId, floorStock.Id, floorStock.RequestedQuantity, floorStock.WardId));

            created++;
        }

        foreach (var use in uses.DistinctBy(u => u.CompoundedPreparationId))
        {
            dbContext.RecallFollowUps.Add(RecallFollowUp.ForPreparation(
                recall.Id, use.StockLotId, use.CompoundedPreparationId, use.Quantity, use.PatientId));

            created++;
        }

        if (created > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(created);
    }
}

// ---- Recording an outcome -------------------------------------------------------------------------

public sealed record RecordRecallFollowUpCommand(
    Guid Id,
    RecallFollowUpStatus Status,
    string? PatientContactReference = null,
    string? EvidenceReference = null,
    string? Notes = null,
    decimal? RetrievedQuantity = null,
    Guid? AttachmentId = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:recalls:manage";

    public string EntityName => "RecallFollowUp";

    public string? EntityId => Id.ToString();
}

public sealed class RecordRecallFollowUpCommandValidator : AbstractValidator<RecordRecallFollowUpCommand>
{
    public RecordRecallFollowUpCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).IsInEnum().NotEqual(RecallFollowUpStatus.Pending);
        RuleFor(x => x.PatientContactReference).MaximumLength(200);
        RuleFor(x => x.EvidenceReference).MaximumLength(200);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.RetrievedQuantity).GreaterThanOrEqualTo(0).When(x => x.RetrievedQuantity is not null);
    }
}

public sealed class RecordRecallFollowUpCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<RecordRecallFollowUpCommand, Result>
{
    public async Task<Result> Handle(RecordRecallFollowUpCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var followUp = await dbContext.RecallFollowUps.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);

        if (followUp is null)
            return Result.Failure(Error.NotFound("RecallFollowUp.NotFound", "The requested follow-up does not exist."));

        try
        {
            followUp.Record(
                request.Status, userId, clock.UtcNow, request.PatientContactReference,
                request.EvidenceReference, request.Notes, request.RetrievedQuantity);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("RecallFollowUp.InvalidOutcome", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("RecallFollowUp.AlreadyClosed", ex.Message));
        }

        if (request.AttachmentId is { } attachmentId)
        {
            if (!await dbContext.PharmacyAttachments.AsNoTracking().AnyAsync(a => a.Id == attachmentId, cancellationToken))
                return Result.Failure(Error.NotFound("PharmacyAttachment.NotFound", "The evidence document does not exist."));

            followUp.AttachEvidence(attachmentId);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Acknowledgement ------------------------------------------------------------------------------

/// <summary>
/// The ward has seen the follow-up (spec §39). Progress, not closure: a recall whose follow-ups are
/// merely acknowledged has not been reconciled, and the balance keeps saying so.
/// </summary>
public sealed record AcknowledgeRecallFollowUpCommand(Guid Id)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:recalls:manage";

    public string EntityName => "RecallFollowUp";

    public string? EntityId => Id.ToString();

    public string? Summary => "Recall follow-up acknowledged";
}

public sealed class AcknowledgeRecallFollowUpCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<AcknowledgeRecallFollowUpCommand, Result>
{
    public async Task<Result> Handle(AcknowledgeRecallFollowUpCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var followUp = await dbContext.RecallFollowUps.FirstOrDefaultAsync(f => f.Id == request.Id, cancellationToken);

        if (followUp is null)
            return Result.Failure(Error.NotFound("RecallFollowUp.NotFound", "The requested follow-up does not exist."));

        try
        {
            followUp.Acknowledge(userId, clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("RecallFollowUp.AlreadyClosed", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Recalls the pharmacy has to act on ----------------------------------------------------------

public sealed record PharmacyRecallDto(
    Guid Id,
    string Number,
    string ItemName,
    string Reason,
    ProductRecallStatus Status,
    RecallClassification Classification,
    DateTimeOffset AnnouncedAt,
    int LotCount,
    int FollowUpCount,
    int OpenFollowUpCount);

/// <summary>
/// The recalls pharmacy has work on (spec §39). This is a **read** of the Inventory recall record --
/// pharmacy never keeps a second one -- with the pharmacy-side follow-up counts alongside, so the
/// worklist can be built without asking two systems and joining by eye.
/// </summary>
public sealed record ListPharmacyRecallsQuery(bool ActiveOnly = true, int Limit = 100)
    : IQuery<Result<IReadOnlyList<PharmacyRecallDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:recalls:read";
}

public sealed class ListPharmacyRecallsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPharmacyRecallsQuery, Result<IReadOnlyList<PharmacyRecallDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyRecallDto>>> Handle(
        ListPharmacyRecallsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ProductRecalls.AsNoTracking();

        if (request.ActiveOnly)
            query = query.Where(r => r.Status == ProductRecallStatus.Active);

        var recalls = await query
            .Take(Math.Clamp(request.Limit, 1, 500))
            .Select(r => new
            {
                r.Id,
                r.Number,
                r.Reason,
                r.Status,
                r.Classification,
                r.AnnouncedAt,
                LotCount = r.Lots.Count,
                ItemName = dbContext.Items.Where(i => i.Id == r.ItemId).Select(i => i.Name).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        if (recalls.Count == 0)
            return Result.Success<IReadOnlyList<PharmacyRecallDto>>([]);

        var recallIds = recalls.Select(r => r.Id).ToList();

        var followUps = await dbContext.RecallFollowUps.AsNoTracking()
            .Where(f => recallIds.Contains(f.ProductRecallId))
            .Select(f => new { f.ProductRecallId, f.Status })
            .ToListAsync(cancellationToken);

        // Newest first, sorted after materializing: SQLite cannot ORDER BY a DateTimeOffset.
        var rows = recalls
            .OrderByDescending(r => r.AnnouncedAt)
            .Select(r =>
            {
                var mine = followUps.Where(f => f.ProductRecallId == r.Id).ToList();

                return new PharmacyRecallDto(
                    r.Id,
                    r.Number,
                    r.ItemName ?? string.Empty,
                    r.Reason,
                    r.Status,
                    r.Classification,
                    r.AnnouncedAt,
                    r.LotCount,
                    mine.Count,
                    mine.Count(f => !f.Status.IsTerminal()));
            })
            .ToList();

        return Result.Success<IReadOnlyList<PharmacyRecallDto>>(rows);
    }
}
