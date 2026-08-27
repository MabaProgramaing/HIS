using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.PathologyReports.Commands.AmendPathologyReport;
using GreenLand.Application.Features.Emr.PathologyReports.Commands.FinalizePathologyReport;
using GreenLand.Application.Features.Emr.PathologyReports.Commands.RecordPathologyReport;
using GreenLand.Application.Features.Emr.PathologyReports.Queries.GetPathologyReportById;
using GreenLand.Application.Features.Emr.PathologyReports.Queries.ListPathologyReportsForPatient;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/pathology-reports")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PathologyReportsController(ISender sender) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPathologyReportByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPathologyReportsForPatientQuery(patientId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Record(RecordPathologyReportCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/finalize")]
    public async Task<IActionResult> Finalize(Guid id, [FromBody] FinalizePathologyReportRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FinalizePathologyReportCommand(id, request.Diagnosis, request.FinalInterpretation), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/amendments")]
    public async Task<IActionResult> Amend(Guid id, [FromBody] AmendPathologyReportRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AmendPathologyReportCommand(id, request.AmendedText, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record FinalizePathologyReportRequest(string Diagnosis, string? FinalInterpretation);

public sealed record AmendPathologyReportRequest(string AmendedText, string Reason);
