using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.WoundAssessments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.WoundAssessments.Queries.ListWoundAssessmentsForPatient;

/// <summary>
/// Orders/filters at the DB level by AssessedAt (DateTimeOffset) -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap").
/// </summary>
public sealed class ListWoundAssessmentsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWoundAssessmentsForPatientQuery, Result<CursorPagedResult<WoundAssessmentDto>>>
{
    public async Task<Result<CursorPagedResult<WoundAssessmentDto>>> Handle(ListWoundAssessmentsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.WoundAssessments.AsNoTracking().Where(w => w.PatientId == request.PatientId);

        if (request.AfterId is not null)
        {
            var afterAssessment = await dbContext.WoundAssessments.AsNoTracking()
                .Where(w => w.Id == request.AfterId)
                .Select(w => new { w.AssessedAt, w.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterAssessment is not null)
            {
                query = query.Where(w => w.AssessedAt < afterAssessment.AssessedAt
                    || (w.AssessedAt == afterAssessment.AssessedAt && w.Id.CompareTo(afterAssessment.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var assessments = await query
            .OrderByDescending(w => w.AssessedAt).ThenBy(w => w.Id)
            .Take(pageSize + 1)
            .Select(w => new WoundAssessmentDto(
                w.Id, w.PatientId, w.EncounterId, w.AnatomicalStructureId, w.Laterality.ToString(), w.Location, w.WoundType,
                w.LengthCm, w.WidthCm, w.DepthCm, w.Stage, w.Appearance, w.Exudate, w.Odor, w.SurroundingSkin, w.Pain,
                w.Treatment, w.Dressing, w.FollowUpDate, w.AssessedBy, w.AssessedAt, w.WoundTypeItemId, w.StageItemId))
            .ToListAsync(cancellationToken);

        var hasMore = assessments.Count > pageSize;
        var pageItems = hasMore ? assessments.Take(pageSize).ToList() : assessments;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<WoundAssessmentDto>(pageItems, nextCursor));
    }
}
