using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.MedicationReconciliations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.MedicationReconciliations.Queries.ListMedicationReconciliationsForPatient;

public sealed class ListMedicationReconciliationsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListMedicationReconciliationsForPatientQuery, Result<IReadOnlyList<MedicationReconciliationDto>>>
{
    public async Task<Result<IReadOnlyList<MedicationReconciliationDto>>> Handle(ListMedicationReconciliationsForPatientQuery request, CancellationToken cancellationToken)
    {
        var reconciliations = await dbContext.MedicationReconciliations.AsNoTracking()
            .Where(r => r.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);

        // Ordered client-side after materialization -- small, never-paginated list; see PROGRESS.md
        // "Known Test Infrastructure Gap" for why DB-level ordering on DateTimeOffset isn't used here.
        var dtos = reconciliations
            .OrderByDescending(r => r.PerformedAt)
            .Select(r => new MedicationReconciliationDto(
                r.Id, r.PatientId, r.EncounterId, r.MedicationOrderId, r.TransitionType.ToString(), r.Classification.ToString(), r.Notes, r.PerformedBy, r.PerformedAt))
            .ToList();

        return Result.Success<IReadOnlyList<MedicationReconciliationDto>>(dtos);
    }
}
