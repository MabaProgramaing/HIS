using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Procedures.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Procedures.Queries;

public sealed class ListProceduresForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListProceduresForPatientQuery, Result<IReadOnlyList<ProcedureRecordDto>>>
{
    public async Task<Result<IReadOnlyList<ProcedureRecordDto>>> Handle(ListProceduresForPatientQuery request, CancellationToken cancellationToken)
    {
        var procedures = await dbContext.ProcedureRecords.AsNoTracking()
            .Where(p => p.PatientId == request.PatientId)
            .Select(p => new ProcedureRecordDto(
                p.Id, p.PatientId, p.EncounterId, p.ClinicalOrderId, p.ProcedureDefinitionId, p.ProcedureName,
                p.IndicationDiagnosisId, p.Indication, p.PerformedAt, p.Location, p.ProviderId, p.Assistants,
                p.Findings, p.Complications, p.Outcome == null ? null : p.Outcome.ToString(), p.MaterialsUsed, p.Notes))
            .ToListAsync(cancellationToken);

        // Ordered in memory: DateTimeOffset ORDER BY is not translatable on the SQLite test provider.
        return Result.Success<IReadOnlyList<ProcedureRecordDto>>(
            procedures.OrderByDescending(p => p.PerformedAt).ToList());
    }
}
