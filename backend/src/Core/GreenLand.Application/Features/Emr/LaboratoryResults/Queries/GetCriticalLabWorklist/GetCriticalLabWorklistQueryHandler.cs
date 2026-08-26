using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.LaboratoryResults.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Queries.GetCriticalLabWorklist;

/// <summary>
/// Cross-patient safety worklist: every critical result nobody has acknowledged yet, with the
/// patient identity attached so the list is actionable without opening each chart first. Ordered
/// oldest-first in memory (DateTimeOffset ordering doesn't translate on the SQLite test
/// provider) so the longest-waiting result is at the top.
/// </summary>
public sealed class GetCriticalLabWorklistQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCriticalLabWorklistQuery, Result<IReadOnlyList<CriticalLabWorklistItemDto>>>
{
    public async Task<Result<IReadOnlyList<CriticalLabWorklistItemDto>>> Handle(
        GetCriticalLabWorklistQuery request, CancellationToken cancellationToken)
    {
        var items = await dbContext.LaboratoryResults.AsNoTracking()
            .Where(result => result.CriticalFlag && result.CriticalAcknowledgedAt == null)
            .Join(
                dbContext.Patients.AsNoTracking(),
                result => result.PatientId,
                patient => patient.Id,
                (result, patient) => new CriticalLabWorklistItemDto(
                    result.Id,
                    patient.Id,
                    patient.Name.FirstName,
                    patient.Name.LastName,
                    patient.Mrn,
                    result.TestName,
                    result.NumericResult,
                    result.TextResult,
                    result.Unit,
                    result.ResultedAt))
            .ToListAsync(cancellationToken);

        var ordered = items
            .OrderBy(item => item.ResultedAt ?? DateTimeOffset.MaxValue)
            .ToList();

        return Result.Success<IReadOnlyList<CriticalLabWorklistItemDto>>(ordered);
    }
}
