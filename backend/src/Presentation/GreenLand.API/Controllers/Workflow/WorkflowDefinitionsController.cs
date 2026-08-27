using GreenLand.API.Extensions;
using GreenLand.Application.Features.Workflow.Definitions.Commands.CreateWorkflowDefinition;
using GreenLand.Application.Features.Workflow.EntityTypes.Commands.CreateWorkflowEntityType;
using GreenLand.Application.Features.Workflow.EntityTypes.Queries.ListWorkflowEntityTypes;
using GreenLand.Application.Features.Workflow.Definitions.Commands.PublishWorkflowDefinition;
using GreenLand.Application.Features.Workflow.Definitions.Commands.UpdateWorkflowDefinitionDraft;
using GreenLand.Application.Features.Workflow.Definitions.Queries.GetWorkflowDefinition;
using GreenLand.Application.Features.Workflow.Definitions.Queries.ListWorkflowDefinitions;
using GreenLand.Application.Features.Workflow.Definitions.Queries.ValidateWorkflowDefinitionDraft;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Workflow;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/workflow/definitions")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkflowDefinitionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWorkflowDefinitionsQuery(includeArchived), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("entity-types")]
    public async Task<IActionResult> ListEntityTypes(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListWorkflowEntityTypesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("entity-types")]
    public async Task<IActionResult> CreateEntityType(CreateWorkflowEntityTypeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkflowDefinitionQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/validation")]
    public async Task<IActionResult> ValidateDraft(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ValidateWorkflowDefinitionDraftQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateWorkflowDefinitionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/draft")]
    public async Task<IActionResult> UpdateDraft(Guid id, [FromBody] UpdateWorkflowDefinitionDraftRequest request, CancellationToken cancellationToken)
    {
        var command = new UpdateWorkflowDefinitionDraftCommand(id, request.StepsJson, request.ChangeReason);
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishWorkflowDefinitionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record UpdateWorkflowDefinitionDraftRequest(string StepsJson, string? ChangeReason);
