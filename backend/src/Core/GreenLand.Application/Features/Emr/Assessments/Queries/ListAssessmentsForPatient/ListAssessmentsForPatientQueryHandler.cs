using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Assessments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Assessments.Queries.ListAssessmentsForPatient;

/// <summary>
/// Orders/filters at the DB level by AssessedAt (DateTimeOffset) -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap"),
/// same as ListClinicalNotesForPatientQueryHandler / ListVitalSignsForPatientQueryHandler.
/// </summary>
public sealed class ListAssessmentsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAssessmentsForPatientQuery, Result<CursorPagedResult<AssessmentDto>>>
{
    public async Task<Result<CursorPagedResult<AssessmentDto>>> Handle(ListAssessmentsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Assessments.AsNoTracking().Where(a => a.PatientId == request.PatientId);

        if (request.AfterId is not null)
        {
            var afterAssessment = await dbContext.Assessments.AsNoTracking()
                .Where(a => a.Id == request.AfterId)
                .Select(a => new { a.AssessedAt, a.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterAssessment is not null)
            {
                query = query.Where(a => a.AssessedAt < afterAssessment.AssessedAt
                    || (a.AssessedAt == afterAssessment.AssessedAt && a.Id.CompareTo(afterAssessment.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var assessments = await query
            .OrderByDescending(a => a.AssessedAt).ThenBy(a => a.Id)
            .Take(pageSize + 1)
            .Select(a => new AssessmentDto(
                a.Id, a.PatientId, a.EncounterId, a.AssessmentType, a.Score, a.Interpretation, a.Findings, a.Notes, a.AssessedBy, a.AssessedAt, a.AssessmentTypeItemId,
                a.CorrectsAssessmentId, a.EnteredInErrorAt, a.EnteredInErrorReason))
            .ToListAsync(cancellationToken);

        var hasMore = assessments.Count > pageSize;
        var pageItems = hasMore ? assessments.Take(pageSize).ToList() : assessments;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<AssessmentDto>(pageItems, nextCursor));
    }
}
