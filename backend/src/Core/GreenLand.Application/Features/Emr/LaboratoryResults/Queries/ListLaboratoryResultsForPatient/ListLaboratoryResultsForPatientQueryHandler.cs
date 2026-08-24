using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.LaboratoryResults.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Queries.ListLaboratoryResultsForPatient;

/// <summary>
/// Orders/filters at the DB level by CreatedAt (DateTimeOffset, not the nullable ResultedAt) --
/// correct for Postgres, not unit-testable under the SQLite fixture (see PROGRESS.md "Known Test
/// Infrastructure Gap").
/// </summary>
public sealed class ListLaboratoryResultsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLaboratoryResultsForPatientQuery, Result<CursorPagedResult<LaboratoryResultDto>>>
{
    public async Task<Result<CursorPagedResult<LaboratoryResultDto>>> Handle(ListLaboratoryResultsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LaboratoryResults.AsNoTracking().Where(r => r.PatientId == request.PatientId);

        if (request.AfterId is not null)
        {
            var afterResult = await dbContext.LaboratoryResults.AsNoTracking()
                .Where(r => r.Id == request.AfterId)
                .Select(r => new { r.CreatedAt, r.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterResult is not null)
            {
                query = query.Where(r => r.CreatedAt < afterResult.CreatedAt
                    || (r.CreatedAt == afterResult.CreatedAt && r.Id.CompareTo(afterResult.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var results = await query
            .OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id)
            .Take(pageSize + 1)
            .Select(r => new LaboratoryResultDto(
                r.Id, r.PatientId, r.ClinicalOrderId, r.Domain.ToString(), r.TestName, r.Panel, r.SpecimenInfo, r.CollectedAt, r.ResultedAt,
                r.NumericResult, r.TextResult, r.Unit, r.ReferenceRange, r.AbnormalFlag, r.CriticalFlag, r.Interpretation, r.Status.ToString(),
                r.PerformingLaboratory, r.VerifiedBy, r.VerifiedAt, r.Comments, r.CorrectsResultId, r.CriticalAcknowledgedBy, r.CriticalAcknowledgedAt))
            .ToListAsync(cancellationToken);

        var hasMore = results.Count > pageSize;
        var pageItems = hasMore ? results.Take(pageSize).ToList() : results;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<LaboratoryResultDto>(pageItems, nextCursor));
    }
}
