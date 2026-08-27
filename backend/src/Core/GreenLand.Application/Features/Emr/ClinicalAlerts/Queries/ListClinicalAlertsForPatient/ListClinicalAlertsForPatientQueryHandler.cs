using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ClinicalAlerts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ClinicalAlerts.Queries.ListClinicalAlertsForPatient;

/// <summary>
/// Orders/filters at the DB level by CreatedAt (DateTimeOffset) -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap").
/// </summary>
public sealed class ListClinicalAlertsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListClinicalAlertsForPatientQuery, Result<CursorPagedResult<ClinicalAlertDto>>>
{
    public async Task<Result<CursorPagedResult<ClinicalAlertDto>>> Handle(ListClinicalAlertsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ClinicalAlerts.AsNoTracking().Where(a => a.PatientId == request.PatientId);

        if (request.Status is not null)
            query = query.Where(a => a.Status == request.Status);

        if (request.AfterId is not null)
        {
            var afterAlert = await dbContext.ClinicalAlerts.AsNoTracking()
                .Where(a => a.Id == request.AfterId)
                .Select(a => new { a.CreatedAt, a.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterAlert is not null)
            {
                query = query.Where(a => a.CreatedAt < afterAlert.CreatedAt
                    || (a.CreatedAt == afterAlert.CreatedAt && a.Id.CompareTo(afterAlert.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var alerts = await query
            .OrderByDescending(a => a.CreatedAt).ThenBy(a => a.Id)
            .Take(pageSize + 1)
            .Select(a => new ClinicalAlertDto(
                a.Id, a.PatientId, a.AlertType.ToString(), a.Severity.ToString(), a.Message, a.Recommendation,
                a.Source, a.RuleVersion, a.RelatedEntityType, a.RelatedEntityId, a.Status.ToString(), a.ExpiresAt,
                a.AcknowledgedBy, a.AcknowledgedAt, a.OverriddenBy, a.OverriddenAt, a.OverrideReason, a.CreatedAt, a.OverrideReasonItemId))
            .ToListAsync(cancellationToken);

        var hasMore = alerts.Count > pageSize;
        var pageItems = hasMore ? alerts.Take(pageSize).ToList() : alerts;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ClinicalAlertDto>(pageItems, nextCursor));
    }
}
