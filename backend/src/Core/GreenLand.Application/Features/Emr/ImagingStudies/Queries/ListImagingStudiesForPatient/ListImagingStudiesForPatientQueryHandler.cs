using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.ImagingStudies.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.ImagingStudies.Queries.ListImagingStudiesForPatient;

/// <summary>
/// Orders/filters at the DB level by CreatedAt (DateTimeOffset) -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap").
/// </summary>
public sealed class ListImagingStudiesForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListImagingStudiesForPatientQuery, Result<CursorPagedResult<ImagingStudyDto>>>
{
    public async Task<Result<CursorPagedResult<ImagingStudyDto>>> Handle(ListImagingStudiesForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ImagingStudies.AsNoTracking().Where(s => s.PatientId == request.PatientId);

        if (request.AfterId is not null)
        {
            var afterStudy = await dbContext.ImagingStudies.AsNoTracking()
                .Where(s => s.Id == request.AfterId)
                .Select(s => new { s.CreatedAt, s.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterStudy is not null)
            {
                query = query.Where(s => s.CreatedAt < afterStudy.CreatedAt
                    || (s.CreatedAt == afterStudy.CreatedAt && s.Id.CompareTo(afterStudy.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var studies = await query
            .OrderByDescending(s => s.CreatedAt).ThenBy(s => s.Id)
            .Take(pageSize + 1)
            .Select(s => new ImagingStudyDto(
                s.Id, s.PatientId, s.EncounterId, s.ClinicalOrderId, s.Modality.ToString(), s.BodyPart, s.Laterality.ToString(),
                s.RequestedAt, s.PerformedAt, s.OrderingProviderId, s.Indication, s.Status.ToString(), s.RadiologistId,
                s.Report, s.Impression, s.Findings, s.RelatedDiagnosisId, s.ExternalImageReference, s.IsExternal, s.SourceFacility,
                s.StudyInstanceUid, s.SeriesInstanceUid, s.SopInstanceUid, s.RadiologyStudyDefinitionId))
            .ToListAsync(cancellationToken);

        var hasMore = studies.Count > pageSize;
        var pageItems = hasMore ? studies.Take(pageSize).ToList() : studies;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ImagingStudyDto>(pageItems, nextCursor));
    }
}
