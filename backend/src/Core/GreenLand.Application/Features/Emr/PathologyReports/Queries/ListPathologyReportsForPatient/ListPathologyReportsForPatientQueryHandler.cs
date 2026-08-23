using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.PathologyReports.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.PathologyReports.Queries.ListPathologyReportsForPatient;

public sealed class ListPathologyReportsForPatientQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPathologyReportsForPatientQuery, Result<IReadOnlyList<PathologyReportSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<PathologyReportSummaryDto>>> Handle(ListPathologyReportsForPatientQuery request, CancellationToken cancellationToken)
    {
        var reports = await dbContext.PathologyReports.AsNoTracking()
            .Where(r => r.PatientId == request.PatientId)
            .ToListAsync(cancellationToken);

        // Ordered client-side after materialization -- small, never-paginated list; see PROGRESS.md
        // "Known Test Infrastructure Gap" for why DB-level ordering on DateTimeOffset isn't used here.
        var dtos = reports
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new PathologyReportSummaryDto(r.Id, r.PatientId, r.SpecimenDescription, r.Diagnosis, r.Status.ToString(), r.ReportedAt, r.CreatedAt))
            .ToList();

        return Result.Success<IReadOnlyList<PathologyReportSummaryDto>>(dtos);
    }
}
