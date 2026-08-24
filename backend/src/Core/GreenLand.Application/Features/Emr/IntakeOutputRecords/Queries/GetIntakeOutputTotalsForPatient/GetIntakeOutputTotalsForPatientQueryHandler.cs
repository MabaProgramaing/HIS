using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.IntakeOutputRecords.DTOs;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.IntakeOutputRecords.Queries.GetIntakeOutputTotalsForPatient;

/// <summary>
/// Filters/sums client-side after materialization -- EF Core's SQLite provider cannot translate
/// WHERE comparisons on DateTimeOffset columns (see PROGRESS.md "Known Test Infrastructure Gap");
/// Npgsql handles it fine, but a per-patient record set is small enough that client-side
/// filtering costs nothing and keeps the query portable across both providers.
/// </summary>
public sealed class GetIntakeOutputTotalsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetIntakeOutputTotalsForPatientQuery, Result<IntakeOutputTotalsDto>>
{
    public async Task<Result<IntakeOutputTotalsDto>> Handle(GetIntakeOutputTotalsForPatientQuery request, CancellationToken cancellationToken)
    {
        var records = await dbContext.IntakeOutputRecords.AsNoTracking()
            .Where(r => r.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);

        var inRange = records.Where(r => r.RecordedAt >= request.From && r.RecordedAt < request.To).ToList();

        var totalIntake = inRange.Where(r => r.Type == IntakeOutputType.Intake).Sum(r => r.AmountMl);
        var totalOutput = inRange.Where(r => r.Type == IntakeOutputType.Output).Sum(r => r.AmountMl);

        return Result.Success(new IntakeOutputTotalsDto(totalIntake, totalOutput, totalIntake - totalOutput));
    }
}
