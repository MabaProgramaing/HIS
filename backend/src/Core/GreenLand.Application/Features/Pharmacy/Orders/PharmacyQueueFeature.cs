using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Orders;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PharmacyQueueItemDto(
    Guid Id,
    Guid MedicationOrderId,
    Guid PatientId,
    string PatientName,
    string? PatientMrn,
    Guid EncounterId,
    Guid? MedicationConceptId,
    string MedicationDisplay,
    string? DoseDisplay,
    MedicationRoute Route,
    string? FrequencyDisplay,
    DateOnly StartDate,
    DateOnly? EndDate,
    OrderPriority Priority,
    PharmacyOrderStatus Status,
    int OrderVersion,
    DateTimeOffset ReceivedAt,
    decimal? RequestedQuantity,
    decimal DispensedQuantity,
    decimal? RemainingQuantity,
    Guid? StockReservationId,
    decimal? ReservedStockQuantity,
    Guid? PharmacyLocationId,
    string? PharmacyLocationName,
    bool IsControlled,
    bool IsHighAlert,
    FormularyStatus? FormularyStatus,
    bool RequiresFormularyApproval,
    bool IsVerifiedForCurrentVersion,
    int OpenClarificationCount,
    string? Instructions,
    /* HIS-075: a dispense of this order that Inventory refused and that awaits "Retry issue". */
    Guid? StockIssuePendingDispenseId = null,
    /* HIS-082: the version this one replaced, and what the prescriber changed. Null on a first version. */
    Guid? SupersedesPharmacyOrderId = null,
    string? AmendmentReason = null,
    PharmacyOrderAmendmentDto? Amendment = null);

/// <summary>
/// What changed between the previous version of a clinical order and this one (spec §15; HIS-082).
/// The card shows this so a pharmacist sees <em>what</em> the prescriber altered, not merely that
/// something was altered -- "v2" on its own tells nobody whether to re-check the dose.
/// </summary>
public sealed record PharmacyOrderAmendmentDto(
    Guid PreviousPharmacyOrderId,
    int PreviousVersion,
    bool MedicationChanged,
    bool DoseChanged,
    bool RouteChanged,
    bool FrequencyChanged,
    bool ScheduleChanged,
    string PreviousMedicationDisplay,
    string? PreviousDoseDisplay,
    MedicationRoute PreviousRoute,
    string? PreviousFrequencyDisplay,
    DateOnly PreviousStartDate,
    DateOnly? PreviousEndDate,
    decimal PreviousDispensedQuantity,
    string? Reason)
{
    /// <summary>True when nothing clinically material moved -- a re-issue of the same text.</summary>
    public bool IsEmpty => !MedicationChanged && !DoseChanged && !RouteChanged && !FrequencyChanged && !ScheduleChanged;
}

// ---- Shared projection -----------------------------------------------------------------------

/// <summary>
/// Builds the queue row for a set of orders. Shared by the worklist and the single-order read so the
/// two can never disagree about what "verified" or "requires approval" means for the same order.
/// </summary>
internal static class PharmacyQueueProjection
{
    internal static async Task<List<PharmacyQueueItemDto>> BuildAsync(
        IApplicationDbContext dbContext,
        IQueryable<PharmacyOrder> query,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var rows = await query
            .Select(o => new
            {
                Order = o,
                Patient = dbContext.Patients.Where(p => p.Id == o.PatientId)
                    .Select(p => new { p.Mrn, p.Name.FirstName, p.Name.LastName })
                    .FirstOrDefault(),
                LocationName = dbContext.PharmacyLocations.Where(l => l.Id == o.PharmacyLocationId)
                    .Select(l => l.NameEn).FirstOrDefault(),
                Concept = dbContext.MedicationConcepts.Where(c => c.Id == o.MedicationConceptId)
                    .Select(c => new { c.IsControlled, c.IsHighAlert }).FirstOrDefault(),
                // The decision in force today, not the newest row: one that takes effect next month
                // must not colour today's queue (spec §6).
                Formulary = dbContext.FormularyEntries
                    .Where(f => f.MedicationConceptId == o.MedicationConceptId
                                && f.EffectiveFrom <= today
                                && (f.EffectiveTo == null || f.EffectiveTo >= today))
                    .OrderByDescending(f => f.Version)
                    .Select(f => new { f.Status, f.RequiresApproval })
                    .FirstOrDefault(),
                // Verified means verified for the order's *current* version -- an amendment
                // invalidates the earlier review (spec §15).
                IsVerified = dbContext.PharmacyVerifications.Any(
                    v => v.PharmacyOrderId == o.Id
                         && v.OrderVersion == o.OrderVersion
                         && (v.Outcome == VerificationOutcome.Verified || v.Outcome == VerificationOutcome.VerifiedWithIntervention)),
                OpenClarifications = dbContext.PrescriberClarifications
                    .Count(c => c.PharmacyOrderId == o.Id && c.Status == ClarificationStatus.Open),
                StockIssuePendingDispenseId = dbContext.Dispenses
                    .Where(d => d.PharmacyOrderId == o.Id && d.Status == DispenseStatus.StockIssuePending)
                    .Select(d => (Guid?)d.Id)
                    .FirstOrDefault(),
                // The version this one replaced, so the card can say what the prescriber changed
                // rather than only that something changed (HIS-082).
                Previous = dbContext.PharmacyOrders
                    .Where(p => p.Id == o.SupersedesPharmacyOrderId)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new PharmacyQueueItemDto(
            r.Order.Id,
            r.Order.MedicationOrderId,
            r.Order.PatientId,
            r.Patient is null ? string.Empty : $"{r.Patient.FirstName} {r.Patient.LastName}",
            r.Patient?.Mrn,
            r.Order.EncounterId,
            r.Order.MedicationConceptId,
            r.Order.MedicationDisplay,
            r.Order.DoseDisplay,
            r.Order.Route,
            r.Order.FrequencyDisplay,
            r.Order.StartDate,
            r.Order.EndDate,
            r.Order.Priority,
            r.Order.Status,
            r.Order.OrderVersion,
            r.Order.ReceivedAt,
            r.Order.RequestedQuantity,
            r.Order.DispensedQuantity,
            r.Order.RemainingQuantity,
            r.Order.StockReservationId,
            r.Order.ReservedStockQuantity,
            r.Order.PharmacyLocationId,
            r.LocationName,
            r.Concept?.IsControlled ?? false,
            r.Concept?.IsHighAlert ?? false,
            r.Formulary?.Status,
            r.Formulary?.RequiresApproval ?? false,
            r.IsVerified,
            r.OpenClarifications,
            r.Order.Instructions,
            r.StockIssuePendingDispenseId,
            r.Order.SupersedesPharmacyOrderId,
            r.Order.AmendmentReason,
            r.Previous is null ? null : PharmacyOrderAmendments.Between(r.Previous, r.Order))).ToList();
    }
}

// ---- Queue -----------------------------------------------------------------------------------

/// <summary>
/// The pharmacy worklist (spec §12, §13, §46.1). Ordered STAT-first then oldest-first, because the
/// queue's job is to answer "what do I pick up next", not "what arrived most recently".
/// </summary>
public sealed record GetPharmacyQueueQuery(
    PharmacyOrderStatus? Status = null,
    OrderPriority? Priority = null,
    Guid? PharmacyLocationId = null,
    Guid? PatientId = null,
    bool UnresolvedMedicationOnly = false,
    bool AwaitingVerificationOnly = false,
    string? Search = null,
    int Limit = 100) : IQuery<Result<IReadOnlyList<PharmacyQueueItemDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:orders:read";
}

public sealed class GetPharmacyQueueQueryValidator : AbstractValidator<GetPharmacyQueueQuery>
{
    public GetPharmacyQueueQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
        RuleFor(x => x.Limit).InclusiveBetween(1, 500);
    }
}

public sealed class GetPharmacyQueueQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetPharmacyQueueQuery, Result<IReadOnlyList<PharmacyQueueItemDto>>>
{
    public async Task<Result<IReadOnlyList<PharmacyQueueItemDto>>> Handle(
        GetPharmacyQueueQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        // Superseded versions are history, never worklist: the live version of the same clinical
        // order is in the queue beside them (HIS-082).
        var query = dbContext.PharmacyOrders.AsNoTracking().Where(o => o.IsCurrentVersion);

        if (request.Status is { } status)
            query = query.Where(o => o.Status == status);
        else
            query = query.Where(o => o.Status != PharmacyOrderStatus.Dispensed && o.Status != PharmacyOrderStatus.Cancelled);

        if (request.Priority is { } priority)
            query = query.Where(o => o.Priority == priority);

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(o => o.PharmacyLocationId == locationId);

        if (request.PatientId is { } patientId)
            query = query.Where(o => o.PatientId == patientId);

        if (request.UnresolvedMedicationOnly)
            query = query.Where(o => o.MedicationConceptId == null);

        if (request.AwaitingVerificationOnly)
        {
            query = query.Where(o => !dbContext.PharmacyVerifications.Any(
                v => v.PharmacyOrderId == o.Id && v.OrderVersion == o.OrderVersion));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(o => o.MedicationDisplay.ToLower().Contains(term));
        }

        // Priority is stored as its name, so ordering by the column would sort alphabetically and put
        // Urgent ahead of STAT. Rank it explicitly instead -- this translates to a CASE and is correct
        // regardless of how the enum is persisted.
        var ordered = query
            .OrderBy(o => o.Priority == OrderPriority.Stat ? 0 : o.Priority == OrderPriority.Urgent ? 1 : 2)
            .Take(request.Limit);

        var items = await PharmacyQueueProjection.BuildAsync(dbContext, ordered, today, cancellationToken);

        // Oldest-first within a priority tier is applied after materializing: SQLite (used by the
        // tests) cannot ORDER BY a DateTimeOffset, and the page is already bounded by Limit.
        var sorted = items
            .OrderBy(i => i.Priority == OrderPriority.Stat ? 0 : i.Priority == OrderPriority.Urgent ? 1 : 2)
            .ThenBy(i => i.ReceivedAt)
            .ToList();

        return Result.Success<IReadOnlyList<PharmacyQueueItemDto>>(sorted);
    }
}

public sealed record GetPharmacyOrderQuery(Guid Id)
    : IQuery<Result<PharmacyQueueItemDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:orders:read";
}

public sealed class GetPharmacyOrderQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetPharmacyOrderQuery, Result<PharmacyQueueItemDto>>
{
    public async Task<Result<PharmacyQueueItemDto>> Handle(GetPharmacyOrderQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var items = await PharmacyQueueProjection.BuildAsync(
            dbContext,
            dbContext.PharmacyOrders.AsNoTracking().Where(o => o.Id == request.Id),
            today,
            cancellationToken);

        return items.Count == 0
            ? Result.Failure<PharmacyQueueItemDto>(Error.NotFound(
                "PharmacyOrder.NotFound", "The requested pharmacy order does not exist."))
            : Result.Success(items[0]);
    }
}

// ---- Order management ------------------------------------------------------------------------

/// <summary>
/// Maps an order whose clinical catalog entry has no linked pharmacy concept (spec §15). Explicit
/// rather than automatic: this is a pharmacist deciding what was actually meant.
/// </summary>
public sealed record ResolveOrderMedicationCommand(Guid PharmacyOrderId, Guid MedicationConceptId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:orders:manage";

    public string EntityName => "PharmacyOrder";

    public string? EntityId => PharmacyOrderId.ToString();
}

public sealed class ResolveOrderMedicationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ResolveOrderMedicationCommand, Result>
{
    public async Task<Result> Handle(ResolveOrderMedicationCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.PharmacyOrders.FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure(Error.NotFound("PharmacyOrder.NotFound", "The requested pharmacy order does not exist."));

        var concept = await dbContext.MedicationConcepts.AsNoTracking()
            .Where(c => c.Id == request.MedicationConceptId && c.IsActive)
            .Select(c => new { c.AntimicrobialLevel })
            .FirstOrDefaultAsync(cancellationToken);

        if (concept is null)
            return Result.Failure(Error.Validation("PharmacyOrder.InvalidMedication", "The selected medication is not an active catalog entry."));

        order.ResolveMedication(request.MedicationConceptId);

        // Mapping an unresolved order onto a restricted antimicrobial is the moment stewardship learns
        // of it (spec §23): intake could not tell, because the order carried no concept then.
        order.RaiseRestrictedAntimicrobialRequested(concept.AntimicrobialLevel);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record AssignOrderToLocationCommand(Guid PharmacyOrderId, Guid PharmacyLocationId)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:orders:manage";

    public string EntityName => "PharmacyOrder";

    public string? EntityId => PharmacyOrderId.ToString();
}

public sealed class AssignOrderToLocationCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AssignOrderToLocationCommand, Result>
{
    public async Task<Result> Handle(AssignOrderToLocationCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.PharmacyOrders.FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure(Error.NotFound("PharmacyOrder.NotFound", "The requested pharmacy order does not exist."));

        var location = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == request.PharmacyLocationId && l.IsActive, cancellationToken);

        if (location is null)
            return Result.Failure(Error.Validation("PharmacyOrder.InvalidLocation", "The selected pharmacy location is not active."));

        // Controlled and hazardous medications may only be handled by an authorized store
        // (spec §4, §22, §35). Checked here rather than only at dispensing time so the order is not
        // routed somewhere it can never be filled.
        if (order.MedicationConceptId is { } conceptId)
        {
            var concept = await dbContext.MedicationConcepts.AsNoTracking()
                .Where(c => c.Id == conceptId)
                .Select(c => new { c.IsControlled, c.IsHazardous })
                .FirstOrDefaultAsync(cancellationToken);

            if (concept is { IsControlled: true } && !location.AllowsControlledDrugs)
            {
                return Result.Failure(Error.Conflict(
                    "PharmacyOrder.LocationNotAuthorizedForControlled",
                    "This pharmacy location is not authorized to handle controlled medications."));
            }

            if (concept is { IsHazardous: true } && !location.AllowsHazardous)
            {
                return Result.Failure(Error.Conflict(
                    "PharmacyOrder.LocationNotAuthorizedForHazardous",
                    "This pharmacy location is not authorized to handle hazardous medications."));
            }
        }

        order.AssignToLocation(request.PharmacyLocationId);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record SetOrderPriorityCommand(Guid PharmacyOrderId, OrderPriority Priority)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:orders:manage";

    public string EntityName => "PharmacyOrder";

    public string? EntityId => PharmacyOrderId.ToString();
}

public sealed class SetOrderPriorityCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetOrderPriorityCommand, Result>
{
    public async Task<Result> Handle(SetOrderPriorityCommand request, CancellationToken cancellationToken)
    {
        var order = await dbContext.PharmacyOrders.FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
            return Result.Failure(Error.NotFound("PharmacyOrder.NotFound", "The requested pharmacy order does not exist."));

        order.SetPriority(request.Priority);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
