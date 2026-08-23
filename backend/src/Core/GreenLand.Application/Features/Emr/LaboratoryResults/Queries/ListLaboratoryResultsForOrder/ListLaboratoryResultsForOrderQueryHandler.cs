using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.LaboratoryResults.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Queries.ListLaboratoryResultsForOrder;

public sealed class ListLaboratoryResultsForOrderQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLaboratoryResultsForOrderQuery, Result<IReadOnlyList<LaboratoryResultDto>>>
{
    public async Task<Result<IReadOnlyList<LaboratoryResultDto>>> Handle(ListLaboratoryResultsForOrderQuery request, CancellationToken cancellationToken)
    {
        var results = await dbContext.LaboratoryResults.AsNoTracking()
            .Where(r => r.ClinicalOrderId == request.ClinicalOrderId)
            .ToListAsync(cancellationToken);

        // Ordered client-side after materialization -- small, never-paginated list; see PROGRESS.md
        // "Known Test Infrastructure Gap" for why DB-level ordering on DateTimeOffset isn't used here.
        var dtos = results
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new LaboratoryResultDto(
                r.Id, r.PatientId, r.ClinicalOrderId, r.Domain.ToString(), r.TestName, r.Panel, r.SpecimenInfo, r.CollectedAt, r.ResultedAt,
                r.NumericResult, r.TextResult, r.Unit, r.ReferenceRange, r.AbnormalFlag, r.CriticalFlag, r.Interpretation, r.Status.ToString(),
                r.PerformingLaboratory, r.VerifiedBy, r.VerifiedAt, r.Comments, r.CorrectsResultId, r.CriticalAcknowledgedBy, r.CriticalAcknowledgedAt))
            .ToList();

        return Result.Success<IReadOnlyList<LaboratoryResultDto>>(dtos);
    }
}
