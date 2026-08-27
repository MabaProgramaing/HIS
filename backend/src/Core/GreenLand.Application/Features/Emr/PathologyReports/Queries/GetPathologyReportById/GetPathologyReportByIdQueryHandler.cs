using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.PathologyReports.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Emr.PathologyReports.Queries.GetPathologyReportById;

public sealed class GetPathologyReportByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPathologyReportByIdQuery, Result<PathologyReportDto>>
{
    public async Task<Result<PathologyReportDto>> Handle(GetPathologyReportByIdQuery request, CancellationToken cancellationToken)
    {
        var report = await dbContext.PathologyReports.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (report is null)
            return Result.Failure<PathologyReportDto>(Error.NotFound("PathologyReport.NotFound", $"Pathology report '{request.Id}' was not found."));

        // Amendments are typically few per report; materialized then ordered client-side to avoid
        // the SQLite test-provider's DateTimeOffset ORDER BY gap (documented in PROGRESS.md) --
        // Postgres would handle the DB-side ordering fine, but this keeps the query portable.
        var amendments = (await dbContext.PathologyReportAmendments.AsNoTracking()
            .Where(a => a.PathologyReportId == request.Id)
            .Select(a => new PathologyReportAmendmentDto(a.Id, a.AmendedText, a.Reason, a.AmendedBy, a.AmendedAt))
            .ToListAsync(cancellationToken))
            .OrderBy(a => a.AmendedAt)
            .ToList();

        var dto = new PathologyReportDto(
            report.Id, report.PatientId, report.ClinicalOrderId, report.SpecimenDescription, report.CollectedAt,
            report.GrossDescription, report.MicroscopicDescription, report.Diagnosis, report.FinalInterpretation,
            report.PathologistId, report.Status.ToString(), report.ReportedAt, amendments);

        return Result.Success(dto);
    }
}
