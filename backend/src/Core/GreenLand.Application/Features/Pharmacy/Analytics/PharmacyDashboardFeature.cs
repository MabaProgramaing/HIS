using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Analytics;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>
/// What the pharmacy has to act on right now (spec §46.1). Every figure is a count of work, not a
/// score: a dashboard that reports how well yesterday went does not tell anyone what to pick up.
/// </summary>
public sealed record OperationalDashboardDto(
    int AwaitingVerification,
    int UrgentAwaitingVerification,
    int? OldestUrgentWaitMinutes,
    int ClarificationsPending,
    int VerifiedAwaitingPreparation,
    int PreparationsAwaitingCheck,
    int ReadyForDelivery,
    int PartiallyFilled,
    int ActiveShortages,
    int CriticalShortages,
    int OpenRecallFollowUps,
    int CompoundingQueue,
    int OverdueCompounding);

/// <summary>
/// The clinical safety picture (spec §46.2). The acceptance rate is null rather than zero when nothing
/// has been decided yet -- an empty denominator is not a rejection.
/// </summary>
public sealed record SafetyDashboardDto(
    int HighSeverityIssuesRaised,
    int HighSeverityIssuesOverridden,
    int InterventionsRaised,
    int InterventionsPending,
    decimal? InterventionAcceptanceRate,
    int StewardshipInterventions,
    int OpenControlledDiscrepancies,
    int EscalatedControlledDiscrepancies,
    int HighAlertDispenses,
    int CriticalClarificationsPending,
    int DegradedDecisionSupportVerifications);

// ---- Operational -------------------------------------------------------------------------------

public sealed record GetOperationalDashboardQuery(Guid? PharmacyLocationId = null)
    : IQuery<Result<OperationalDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

public sealed class GetOperationalDashboardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetOperationalDashboardQuery, Result<OperationalDashboardDto>>
{
    public async Task<Result<OperationalDashboardDto>> Handle(
        GetOperationalDashboardQuery request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;

        var orders = dbContext.PharmacyOrders.AsNoTracking();

        if (request.PharmacyLocationId is { } locationId)
            orders = orders.Where(o => o.PharmacyLocationId == locationId);

        // Materialized before any time arithmetic: SQLite cannot compare or order a DateTimeOffset,
        // and the working set here is the open queue rather than the whole history.
        var openOrders = await orders
            .Where(o => o.Status != PharmacyOrderStatus.Dispensed
                        && o.Status != PharmacyOrderStatus.Cancelled
                        && o.Status != PharmacyOrderStatus.Rejected)
            .Select(o => new { o.Id, o.Status, o.Priority, o.ReceivedAt, o.DispensedQuantity })
            .ToListAsync(cancellationToken);

        var awaitingVerification = openOrders
            .Where(o => o.Status is PharmacyOrderStatus.Received or PharmacyOrderStatus.UnderReview)
            .ToList();

        var urgent = awaitingVerification
            .Where(o => o.Priority is OrderPriority.Stat or OrderPriority.Urgent)
            .ToList();

        var oldestUrgentWait = urgent.Count == 0
            ? (int?)null
            : (int)urgent.Min(o => (now - o.ReceivedAt).TotalMinutes);

        var clarificationsPending = await dbContext.PrescriberClarifications.AsNoTracking()
            .CountAsync(c => c.Status == ClarificationStatus.Open, cancellationToken);

        var readyForDelivery = await ReadyForDeliveryCountAsync(request.PharmacyLocationId, cancellationToken);

        var preparationsAwaitingCheck = await dbContext.CompoundedPreparations.AsNoTracking()
            .CountAsync(
                p => p.Status == PreparationStatus.AwaitingCheck
                     && (request.PharmacyLocationId == null || p.PharmacyLocationId == request.PharmacyLocationId),
                cancellationToken);

        var compoundingOrders = await dbContext.CompoundingOrders.AsNoTracking()
            .Where(o => (o.Status == CompoundingOrderStatus.Requested || o.Status == CompoundingOrderStatus.InPreparation)
                        && (request.PharmacyLocationId == null || o.PharmacyLocationId == request.PharmacyLocationId))
            .Select(o => new { o.RequiredBy })
            .ToListAsync(cancellationToken);

        var shortages = await dbContext.MedicationShortages.AsNoTracking()
            .Where(s => s.EndDate == null
                        && (request.PharmacyLocationId == null
                            || s.PharmacyLocationId == null
                            || s.PharmacyLocationId == request.PharmacyLocationId))
            .Select(s => s.Severity)
            .ToListAsync(cancellationToken);

        var openFollowUps = await dbContext.RecallFollowUps.AsNoTracking()
            .CountAsync(
                f => f.Status != RecallFollowUpStatus.Returned
                     && f.Status != RecallFollowUpStatus.Destroyed
                     && f.Status != RecallFollowUpStatus.NotRetrievable,
                cancellationToken);

        return Result.Success(new OperationalDashboardDto(
            awaitingVerification.Count,
            urgent.Count,
            oldestUrgentWait,
            clarificationsPending,
            openOrders.Count(o => o.Status is PharmacyOrderStatus.ReadyForPreparation or PharmacyOrderStatus.Prepared),
            preparationsAwaitingCheck,
            readyForDelivery,
            openOrders.Count(o => o.DispensedQuantity > 0),
            shortages.Count,
            shortages.Count(s => s is ShortageSeverity.Critical or ShortageSeverity.Unavailable),
            openFollowUps,
            compoundingOrders.Count,
            compoundingOrders.Count(o => o.RequiredBy is { } due && due < now)));
    }

    private async Task<int> ReadyForDeliveryCountAsync(Guid? pharmacyLocationId, CancellationToken cancellationToken)
    {
        var query = dbContext.Dispenses.AsNoTracking()
            .Where(d => (d.Status == DispenseStatus.Finalized || d.Status == DispenseStatus.PartiallyFinalized)
                        && d.DeliveredAt == null);

        if (pharmacyLocationId is { } locationId)
            query = query.Where(d => d.PharmacyLocationId == locationId);

        return await query.CountAsync(cancellationToken);
    }
}

// ---- Safety ------------------------------------------------------------------------------------

public sealed record GetSafetyDashboardQuery(DateOnly? FromDate = null, DateOnly? ToDate = null)
    : IQuery<Result<SafetyDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:analytics:read";
}

public sealed class GetSafetyDashboardQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<GetSafetyDashboardQuery, Result<SafetyDashboardDto>>
{
    public async Task<Result<SafetyDashboardDto>> Handle(
        GetSafetyDashboardQuery request, CancellationToken cancellationToken)
    {
        var to = request.ToDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var from = request.FromDate ?? to.AddDays(-30);

        var window = new DateWindow(from, to);

        var verifications = await dbContext.PharmacyVerifications.AsNoTracking()
            .Select(v => new { v.Id, v.VerifiedAt, v.DecisionSupportDegraded })
            .ToListAsync(cancellationToken);

        var inWindow = verifications.Where(v => window.Contains(v.VerifiedAt)).ToList();
        var verificationIds = inWindow.Select(v => v.Id).ToList();

        // Contraindicated and significant are the two that a pharmacist is expected to act on; an
        // override of one is the number a safety committee actually reads (spec §17, §46.2).
        var issues = verificationIds.Count == 0
            ? []
            : await dbContext.VerificationIssues.AsNoTracking()
                .Where(i => verificationIds.Contains(i.PharmacyVerificationId)
                            && (i.Severity == VerificationIssueSeverity.Contraindicated
                                || i.Severity == VerificationIssueSeverity.Significant))
                .Select(i => new { i.IsOverridden })
                .ToListAsync(cancellationToken);

        var interventions = await dbContext.ClinicalPharmacyInterventions.AsNoTracking()
            .Select(i => new { i.RaisedAt, i.Outcome, i.InterventionType })
            .ToListAsync(cancellationToken);

        var interventionsInWindow = interventions.Where(i => window.Contains(i.RaisedAt)).ToList();

        var decided = interventionsInWindow
            .Where(i => i.Outcome is not (InterventionOutcome.Pending or InterventionOutcome.NotApplicable))
            .ToList();

        var accepted = decided.Count(i =>
            i.Outcome is InterventionOutcome.Accepted or InterventionOutcome.AcceptedWithModification);

        var discrepancies = await dbContext.ControlledDrugDiscrepancies.AsNoTracking()
            .Where(d => d.Status != ControlledDiscrepancyStatus.Resolved)
            .Select(d => d.Status)
            .ToListAsync(cancellationToken);

        var highAlertDispenses = await HighAlertDispenseCountAsync(window, cancellationToken);

        var criticalClarifications = await dbContext.PrescriberClarifications.AsNoTracking()
            .CountAsync(
                c => c.Status == ClarificationStatus.Open
                     && (c.IssueType == VerificationIssueType.DrugInteraction
                         || c.IssueType == VerificationIssueType.Allergy
                         || c.IssueType == VerificationIssueType.HighAlertMedication),
                cancellationToken);

        return Result.Success(new SafetyDashboardDto(
            issues.Count,
            issues.Count(i => i.IsOverridden),
            interventionsInWindow.Count,
            interventionsInWindow.Count(i => i.Outcome is InterventionOutcome.Pending),
            decided.Count == 0 ? null : decimal.Round(accepted * 100m / decided.Count, 1),
            interventionsInWindow.Count(i => i.InterventionType is InterventionType.AntimicrobialStewardship),
            discrepancies.Count,
            discrepancies.Count(s => s is ControlledDiscrepancyStatus.Escalated),
            highAlertDispenses,
            criticalClarifications,
            inWindow.Count(v => v.DecisionSupportDegraded)));
    }

    private async Task<int> HighAlertDispenseCountAsync(DateWindow window, CancellationToken cancellationToken)
    {
        var lines = await dbContext.DispenseLines.AsNoTracking()
            .Where(l => dbContext.MedicationConcepts.Any(c => c.Id == l.MedicationConceptId && c.IsHighAlert))
            .Select(l => new
            {
                Dispense = dbContext.Dispenses.Where(d => d.Id == l.DispenseId)
                    .Select(d => new { d.FinalizedAt, d.Status }).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return lines.Count(l =>
            l.Dispense is not null
            && l.Dispense.Status.IsDispensed()
            && l.Dispense.FinalizedAt is { } finalizedAt
            && window.Contains(finalizedAt));
    }
}

/// <summary>
/// An inclusive day window, compared in memory. Every pharmacy timestamp is a
/// <see cref="DateTimeOffset"/>, which SQLite cannot compare in SQL, so the analytics deliberately
/// materialize first rather than depending on a provider-specific translation.
/// </summary>
internal readonly record struct DateWindow(DateOnly From, DateOnly To)
{
    internal bool Contains(DateTimeOffset moment)
    {
        var day = DateOnly.FromDateTime(moment.UtcDateTime);

        return day >= From && day <= To;
    }
}
