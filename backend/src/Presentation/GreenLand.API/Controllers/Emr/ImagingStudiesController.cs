using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.ImagingStudies;
using GreenLand.Application.Features.Emr.ImagingStudies.Commands.ChangeImagingStudyStatus;
using GreenLand.Application.Features.Emr.ImagingStudies.Commands.OrderImagingStudy;
using GreenLand.Application.Features.Emr.ImagingStudies.Commands.RecordImagingReport;
using GreenLand.Application.Features.Emr.ImagingStudies.Queries.ListImagingStudiesForPatient;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/imaging-studies")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ImagingStudiesController(ISender sender) : ControllerBase
{
    [HttpGet("pacs-configuration")]
    public async Task<IActionResult> GetPacsConfiguration(CancellationToken cancellationToken)
        => (await sender.Send(new GetPacsConfigurationQuery(), cancellationToken)).ToActionResult(this);

    [HttpPut("pacs-configuration")]
    public async Task<IActionResult> SetPacsConfiguration(SetPacsConfigurationCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListImagingStudiesForPatientQuery(patientId, afterId, pageSize == 0 ? 20 : pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Order(OrderImagingStudyCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/report")]
    public async Task<IActionResult> RecordReport(Guid id, [FromBody] RecordImagingReportRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordImagingReportCommand(id, request.Report, request.Impression, request.Findings), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> ChangeStatus(Guid id, [FromBody] ChangeImagingStudyStatusCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record RecordImagingReportRequest(string Report, string? Impression, string? Findings);
