using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.BusinessRules.Commands.ActivateBusinessRuleDefinition;
using GreenLand.Application.Features.Hr.BusinessRules.Commands.CreateBusinessRuleDefinition;
using GreenLand.Application.Features.Hr.BusinessRules.Commands.DeactivateBusinessRuleDefinition;
using GreenLand.Application.Features.Hr.BusinessRules.Commands.UpdateBusinessRuleDefinition;
using GreenLand.Application.Features.Hr.BusinessRules.Queries.GetBusinessRuleDefinitionById;
using GreenLand.Application.Features.Hr.BusinessRules.Queries.ListBusinessRuleDefinitions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Admin CRUD for the Business Rule Engine (spec §101). See <c>JobsController.GetCredentialRequirements</c>
/// and <c>EmployeesController.GetCredentialCompliance</c> for the one real consumer wired up in this phase.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/business-rules")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class BusinessRuleDefinitionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? category, [FromQuery] bool? isActive, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListBusinessRuleDefinitionsQuery(category, isActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetBusinessRuleDefinitionByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateBusinessRuleDefinitionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateBusinessRuleDefinitionCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ActivateBusinessRuleDefinitionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeactivateBusinessRuleDefinitionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
