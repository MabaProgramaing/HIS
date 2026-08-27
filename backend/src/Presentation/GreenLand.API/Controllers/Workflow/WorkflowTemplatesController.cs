using GreenLand.API.Extensions;
using GreenLand.Application.Features.Workflow.Templates.Commands.CreateWorkflowTemplate;
using GreenLand.Application.Features.Workflow.Templates.Commands.PublishWorkflowTemplate;
using GreenLand.Application.Features.Workflow.Templates.Commands.UpdateWorkflowTemplateDraft;
using GreenLand.Application.Features.Workflow.Templates.Queries.GetWorkflowTemplate;
using GreenLand.Application.Features.Workflow.Templates.Queries.ListWorkflowTemplates;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Workflow;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/workflow/templates")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkflowTemplatesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWorkflowTemplatesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkflowTemplateQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateWorkflowTemplateCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/draft")]
    public async Task<IActionResult> UpdateDraft(Guid id, [FromBody] UpdateWorkflowTemplateDraftRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateWorkflowTemplateDraftCommand(id, request.Subject, request.Body, request.AllowedVariablesCsv),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishWorkflowTemplateCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record UpdateWorkflowTemplateDraftRequest(string Subject, string Body, string AllowedVariablesCsv);
