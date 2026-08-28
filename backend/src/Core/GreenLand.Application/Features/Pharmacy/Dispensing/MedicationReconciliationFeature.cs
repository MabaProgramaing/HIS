using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Dispensing;

/// <summary>
/// One scheduled or recorded administration, read from the EMR (spec §27). Pharmacy consumes this to
/// reconcile and to prioritize; it never writes it. The MAR belongs to Nursing.
/// </summary>
public sealed record AdministrationSummaryDto(
    Guid Id,
    DateTimeOffset ScheduledAt,
    DateTimeOffset? AdministeredAt,
    MedicationAdministrationStatus Status,
    string? Dose,
    string? NotGivenReason);

/// <summary>
/// Dispensed vs administered vs returned for one order (spec §12 "reconcile dispensed vs administered
/// vs returned", §27). The three numbers come from three different owners -- pharmacy dispenses,
/// nursing administrations, pharmacy returns -- and the point of the view is that they are shown side
/// by side rather than reconciled into a single fabricated total.
/// </summary>
public sealed record OrderFulfilmentReconciliationDto(
    Guid PharmacyOrderId,
    Guid MedicationOrderId,
    Guid PatientId,
    string MedicationDisplay,
    PharmacyOrderStatus Status,
    decimal? RequestedQuantity,
    decimal DispensedQuantity,
    decimal ReturnedQuantity,
    decimal WastedQuantity,
    decimal? RemainingQuantity,
    int ScheduledAdministrations,
    int GivenAdministrations,
    int MissedOrHeldAdministrations,
    DateTimeOffset? NextScheduledAt,
    bool HasUndeliveredDispense,
    IReadOnlyList<AdministrationSummaryDto> Administrations);

public sealed record GetOrderFulfilmentReconciliationQuery(Guid PharmacyOrderId)
    : IQuery<Result<OrderFulfilmentReconciliationDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:dispensing:read";
}

public sealed class GetOrderFulfilmentReconciliationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetOrderFulfilmentReconciliationQuery, Result<OrderFulfilmentReconciliationDto>>
{
    public async Task<Result<OrderFulfilmentReconciliationDto>> Handle(
        GetOrderFulfilmentReconciliationQuery request, CancellationToken cancellationToken)
    {
        var order = await dbContext.PharmacyOrders.AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == request.PharmacyOrderId, cancellationToken);

        if (order is null)
        {
            return Result.Failure<OrderFulfilmentReconciliationDto>(Error.NotFound(
                "PharmacyOrder.NotFound", "The requested pharmacy order does not exist."));
        }

        var dispenseIds = await dbContext.Dispenses.AsNoTracking()
            .Where(d => d.PharmacyOrderId == order.Id
                        && (d.Status == DispenseStatus.Finalized || d.Status == DispenseStatus.PartiallyFinalized))
            .Select(d => d.Id)
            .ToListAsync(cancellationToken);

        var returnTotals = await dbContext.PharmacyReturnLines.AsNoTracking()
            .Where(l => dbContext.PharmacyReturns.Any(r => r.Id == l.PharmacyReturnId && r.PharmacyOrderId == order.Id))
            .GroupBy(l => l.Disposition)
            .Select(g => new { Disposition = g.Key, Quantity = g.Sum(l => l.Quantity) })
            .ToListAsync(cancellationToken);

        var returned = returnTotals.Sum(t => t.Quantity);
        var wasted = returnTotals.Where(t => t.Disposition == ReturnDisposition.Waste).Sum(t => t.Quantity);

        // The MAR is the EMR's record; pharmacy reads it to reconcile and to know what is due next.
        var administrations = (await dbContext.MedicationAdministrations.AsNoTracking()
                .Where(a => a.MedicationOrderId == order.MedicationOrderId)
                .Select(a => new AdministrationSummaryDto(
                    a.Id, a.ScheduledAt, a.AdministeredAt, a.Status, a.Dose, a.NotGivenReason))
                .Take(200)
                .ToListAsync(cancellationToken))
            // Chronological after materializing: SQLite cannot ORDER BY a DateTimeOffset.
            .OrderBy(a => a.ScheduledAt)
            .ToList();

        var hasUndelivered = dispenseIds.Count > 0
            && await dbContext.Dispenses.AsNoTracking()
                .AnyAsync(d => dispenseIds.Contains(d.Id) && d.DeliveredAt == null, cancellationToken);

        var scheduled = administrations.Count(a => a.Status == MedicationAdministrationStatus.Scheduled);
        var given = administrations.Count(a => a.Status == MedicationAdministrationStatus.Given);
        var missedOrHeld = administrations.Count(a => a.Status
            is MedicationAdministrationStatus.Missed
            or MedicationAdministrationStatus.Held
            or MedicationAdministrationStatus.NotGiven
            or MedicationAdministrationStatus.Refused);

        var nextScheduled = administrations
            .Where(a => a.Status == MedicationAdministrationStatus.Scheduled)
            .Select(a => (DateTimeOffset?)a.ScheduledAt)
            .FirstOrDefault();

        return Result.Success(new OrderFulfilmentReconciliationDto(
            order.Id,
            order.MedicationOrderId,
            order.PatientId,
            order.MedicationDisplay,
            order.Status,
            order.RequestedQuantity,
            order.DispensedQuantity,
            returned,
            wasted,
            order.RemainingQuantity,
            scheduled,
            given,
            missedOrHeld,
            nextScheduled,
            hasUndelivered,
            administrations));
    }
}
