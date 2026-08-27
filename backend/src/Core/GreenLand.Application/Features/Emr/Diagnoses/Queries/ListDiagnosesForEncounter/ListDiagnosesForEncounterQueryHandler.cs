using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Diagnoses.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Diagnoses.Queries.ListDiagnosesForEncounter;

public sealed class ListDiagnosesForEncounterQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDiagnosesForEncounterQuery, Result<IReadOnlyList<DiagnosisDto>>>
{
    public async Task<Result<IReadOnlyList<DiagnosisDto>>> Handle(ListDiagnosesForEncounterQuery request, CancellationToken cancellationToken)
    {
        var diagnoses = await dbContext.Diagnoses.AsNoTracking()
            .Where(d => d.EncounterId == request.EncounterId)
            .OrderByDescending(d => d.DiagnosedAt)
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

        return Result.Success<IReadOnlyList<DiagnosisDto>>(diagnoses);
    }
}
