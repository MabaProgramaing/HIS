using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.Routing;

// ---- The after-hours report (spec §14, §47; HIS-091) --------------------------------------------
//
// The question this answers is "what happened in this building last night, and who was here". It is
// a question about a night rather than about any one verification, which is why the events are their
// own table and not a flag on three different ones.

public sealed record AfterHoursEventDto(
    Guid Id,
    Guid PharmacyLocationId,
    string? PharmacyLocationName,
    AfterHoursAction Action,
    Guid UserId,
    string UserName,
    DateTimeOffset OccurredAt,
    Guid? PharmacyOrderId,
    string? MedicationDisplay,
    Guid? PatientId,
    string? PatientName,
    Guid? OverrideReasonItemId,
    string? OverrideReasonName,
    string? HoursSummary,
    string? Notes);

/// <param name="Days">How far back from now; 30 unless asked otherwise.</param>
public sealed record AfterHoursReportQuery(
    int Days = 30,
    Guid? PharmacyLocationId = null,
    AfterHoursAction? Action = null)
    : IQuery<Result<IReadOnlyList<AfterHoursEventDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:after-hours:read";
}

public sealed class AfterHoursReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<AfterHoursReportQuery, Result<IReadOnlyList<AfterHoursEventDto>>>
{
    public async Task<Result<IReadOnlyList<AfterHoursEventDto>>> Handle(
        AfterHoursReportQuery request, CancellationToken cancellationToken)
    {
        var since = clock.UtcNow.AddDays(-Math.Clamp(request.Days, 1, 365));

        var rows = await dbContext.AfterHoursEvents.AsNoTracking()
            .Where(e => request.PharmacyLocationId == null || e.PharmacyLocationId == request.PharmacyLocationId)
            .Where(e => request.Action == null || e.Action == request.Action)
            .Select(e => new AfterHoursEventDto(
                e.Id,
                e.PharmacyLocationId,
                dbContext.PharmacyLocations.Where(l => l.Id == e.PharmacyLocationId).Select(l => l.NameEn).FirstOrDefault(),
                e.Action,
                e.UserId,
                dbContext.AppUsers.Where(u => u.Id == e.UserId).Select(u => u.Name.FirstName + " " + u.Name.LastName).FirstOrDefault() ?? string.Empty,
                e.OccurredAt,
                e.PharmacyOrderId,
                dbContext.PharmacyOrders.Where(o => o.Id == e.PharmacyOrderId).Select(o => o.MedicationDisplay).FirstOrDefault(),
                e.PatientId,
                dbContext.Patients.Where(p => p.Id == e.PatientId).Select(p => p.Name.FirstName + " " + p.Name.LastName).FirstOrDefault(),
                e.OverrideReasonItemId,
                dbContext.ClinicalCatalogItems.Where(i => i.Id == e.OverrideReasonItemId).Select(i => i.NameEn).FirstOrDefault(),
                e.HoursSummary,
                e.Notes))
            .ToListAsync(cancellationToken);

        // Materialised before the window and the ordering: SQLite cannot compare a DateTimeOffset.
        return Result.Success<IReadOnlyList<AfterHoursEventDto>>(
            rows.Where(e => e.OccurredAt >= since).OrderByDescending(e => e.OccurredAt).ToList());
    }
}
