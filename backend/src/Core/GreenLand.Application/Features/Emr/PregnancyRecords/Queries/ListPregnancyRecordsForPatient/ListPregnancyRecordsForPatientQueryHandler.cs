using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.PregnancyRecords.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.PregnancyRecords.Queries.ListPregnancyRecordsForPatient;

/// <summary>
/// Not cursor-paginated, unlike most "list for patient" queries in this build -- a patient
/// realistically has a handful of pregnancy records at most, never enough to need it.
/// </summary>
public sealed class ListPregnancyRecordsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPregnancyRecordsForPatientQuery, Result<IReadOnlyList<PregnancyRecordDto>>>
{
    public async Task<Result<IReadOnlyList<PregnancyRecordDto>>> Handle(ListPregnancyRecordsForPatientQuery request, CancellationToken cancellationToken)
    {
        var records = await dbContext.PregnancyRecords.AsNoTracking()
            .Where(r => r.PatientId == request.PatientId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new PregnancyRecordDto(
                r.Id, r.PatientId, r.LastMenstrualPeriodDate, r.EstimatedDueDate, r.Gravidity, r.Parity,
                r.Status.ToString(), r.ConcludedDate, r.Outcome, r.Notes, r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PregnancyRecordDto>>(records);
    }
}
