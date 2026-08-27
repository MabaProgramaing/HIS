using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Problems.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Problems.Queries.ListProblemsForPatient;

public sealed class ListProblemsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListProblemsForPatientQuery, Result<IReadOnlyList<ProblemDto>>>
{
    public async Task<Result<IReadOnlyList<ProblemDto>>> Handle(ListProblemsForPatientQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Problems.AsNoTracking().Where(p => p.PatientId == request.PatientId);

        if (request.Status is not null)
            query = query.Where(p => p.Status == request.Status);

        if (request.Chronicity is not null)
            query = query.Where(p => p.Chronicity == request.Chronicity);

        var problems = await query
            .OrderByDescending(p => p.OnsetDate)
            .ThenByDescending(p => p.CreatedAt)
            .Select(p => new ProblemDto(
                p.Id,
                p.PatientId,
                p.EncounterId,
                p.Description,
                p.Code == null ? null : p.Code.System,
                p.Code == null ? null : p.Code.Code,
                p.Code == null ? null : p.Code.Display,
                p.Status.ToString(),
                p.Chronicity.ToString(),
                p.Certainty.ToString(),
                p.OnsetDate,
                p.ResolvedDate,
                p.Notes,
                p.CreatedAt,
                p.DiagnosisDefinitionId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ProblemDto>>(problems);
    }
}
