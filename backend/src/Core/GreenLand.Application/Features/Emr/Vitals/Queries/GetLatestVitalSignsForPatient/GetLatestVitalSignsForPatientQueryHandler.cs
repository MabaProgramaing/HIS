using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Vitals.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.Vitals.Queries.GetLatestVitalSignsForPatient;

/// <summary>
/// Orders by RecordedAt (DateTimeOffset) at the DB level -- correct for Postgres, not
/// unit-testable under the SQLite fixture (see PROGRESS.md "Known Test Infrastructure Gap").
/// </summary>
public sealed class GetLatestVitalSignsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetLatestVitalSignsForPatientQuery, Result<VitalSignsDto?>>
{
    public async Task<Result<VitalSignsDto?>> Handle(GetLatestVitalSignsForPatientQuery request, CancellationToken cancellationToken)
    {
        var latest = await dbContext.VitalSigns.AsNoTracking()
            .Where(v => v.PatientId == request.PatientId && v.EnteredInErrorAt == null)
            .OrderByDescending(v => v.RecordedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return Result.Success(latest is null ? null : VitalSignsDtoMapper.ToDto(latest));
    }
}
