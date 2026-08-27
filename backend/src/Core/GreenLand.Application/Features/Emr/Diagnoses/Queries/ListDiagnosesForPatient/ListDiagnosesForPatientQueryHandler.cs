using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Diagnoses.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Diagnoses.Queries.ListDiagnosesForPatient;

public sealed class ListDiagnosesForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDiagnosesForPatientQuery, Result<CursorPagedResult<DiagnosisDto>>>
{
    public async Task<Result<CursorPagedResult<DiagnosisDto>>> Handle(ListDiagnosesForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Diagnoses.AsNoTracking().Where(d => d.PatientId == request.PatientId);

        if (request.AfterId is not null)
        {
            var afterDiagnosis = await dbContext.Diagnoses.AsNoTracking()
                .Where(d => d.Id == request.AfterId)
                .Select(d => new { d.DiagnosedAt, d.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterDiagnosis is not null)
            {
                query = query.Where(d => d.DiagnosedAt < afterDiagnosis.DiagnosedAt
                    || (d.DiagnosedAt == afterDiagnosis.DiagnosedAt && d.Id.CompareTo(afterDiagnosis.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var diagnoses = await query
            .OrderByDescending(d => d.DiagnosedAt).ThenBy(d => d.Id)
            .Take(pageSize + 1)
            .Select(d => new DiagnosisDto(
                d.Id,
                d.PatientId,
                d.EncounterId,
                d.ProblemId,
                d.Code.System,
                d.Code.Code,
                d.Code.Display,
                d.ClinicalText,
                d.DiagnosisType.ToString(),
                d.Status.ToString(),
                d.ProviderId,
                d.DiagnosedAt,
                d.DiagnosisDefinitionId))
            .ToListAsync(cancellationToken);

        var hasMore = diagnoses.Count > pageSize;
        var pageItems = hasMore ? diagnoses.Take(pageSize).ToList() : diagnoses;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<DiagnosisDto>(pageItems, nextCursor));
    }
}
