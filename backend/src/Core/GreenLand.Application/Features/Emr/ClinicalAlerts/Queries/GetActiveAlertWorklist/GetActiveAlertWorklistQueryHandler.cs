using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalAlerts.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.Queries.GetActiveAlertWorklist;

/// <summary>
/// Cross-patient worklist of active decision-support alerts awaiting a response, with the patient
/// identity attached. Ordered most-severe-then-oldest in memory (DateTimeOffset ordering doesn't
/// translate on the SQLite test provider) so the most urgent alert is at the top.
/// </summary>
public sealed class GetActiveAlertWorklistQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetActiveAlertWorklistQuery, Result<IReadOnlyList<ActiveAlertWorklistItemDto>>>
{
    public async Task<Result<IReadOnlyList<ActiveAlertWorklistItemDto>>> Handle(
        GetActiveAlertWorklistQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.ClinicalAlerts.AsNoTracking()
            .Where(alert => alert.Status == ClinicalAlertStatus.Active)
            .Join(
                dbContext.Patients.AsNoTracking(),
                alert => alert.PatientId,
                patient => patient.Id,
                (alert, patient) => new
                {
                    alert.Id,
                    PatientId = patient.Id,
                    patient.Name.FirstName,
                    patient.Name.LastName,
                    patient.Mrn,
                    alert.AlertType,
                    alert.Severity,
                    alert.Message,
                    alert.CreatedAt,
                })
            .ToListAsync(cancellationToken);

        var ordered = items
            .OrderByDescending(item => item.Severity)
            .ThenBy(item => item.CreatedAt)
            .Select(item => new ActiveAlertWorklistItemDto(
                item.Id,
                item.PatientId,
                item.FirstName,
                item.LastName,
                item.Mrn,
                item.AlertType.ToString(),
                item.Severity.ToString(),
                item.Message,
                item.CreatedAt))
            .ToList();

        return Result.Success<IReadOnlyList<ActiveAlertWorklistItemDto>>(ordered);
    }
}
