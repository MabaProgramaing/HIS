using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.JobDescriptions.Commands.AcknowledgeJobDescription;
using GreenLand.Application.Features.Hr.JobDescriptions.Commands.ActivateJobDescription;
using GreenLand.Application.Features.Hr.JobDescriptions.Commands.CreateJobDescription;
using GreenLand.Application.Features.Hr.JobDescriptions.Queries.GenerateJobDescriptionDraft;
using GreenLand.Application.Features.Hr.JobDescriptions.Queries.GetJobDescriptionById;
using GreenLand.Application.Features.Hr.JobDescriptions.Queries.ListAcknowledgements;
using GreenLand.Application.Features.Hr.JobDescriptions.Queries.ListJobDescriptions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/job-descriptions")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class JobDescriptionsController(ISender sender) : ControllerBase
{
    public sealed record AcknowledgeRequest(Guid EmployeeId, string SignedBy);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid jobId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListJobDescriptionsQuery(jobId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetJobDescriptionByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/acknowledgements")]
    public async Task<IActionResult> Acknowledgements(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListAcknowledgementsQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record GenerateDraftRequest(Guid JobId, string? AdditionalContext);

    [HttpPost("draft")]
    public async Task<IActionResult> GenerateDraft(GenerateDraftRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GenerateJobDescriptionDraftQuery(request.JobId, request.AdditionalContext), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateJobDescriptionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ActivateJobDescriptionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/acknowledge")]
    [Idempotent]
    public async Task<IActionResult> Acknowledge(Guid id, [FromBody] AcknowledgeRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcknowledgeJobDescriptionCommand(id, request.EmployeeId, request.SignedBy), cancellationToken);
        return result.ToActionResult(this);
    }
}
