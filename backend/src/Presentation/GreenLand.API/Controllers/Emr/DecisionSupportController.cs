using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.DecisionSupport;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/decision-support")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class DecisionSupportController(ISender sender) : ControllerBase
{
    [HttpGet("rules")]
    public async Task<IActionResult> ListRules(CancellationToken cancellationToken)
        => (await sender.Send(new ListDecisionSupportRulesQuery(), cancellationToken)).ToActionResult(this);

    [HttpPost("interactions")]
    public async Task<IActionResult> CreateInteraction(CreateDrugInteractionRuleCommand command, CancellationToken cancellationToken)
        => await Created(sender.Send(command, cancellationToken));

    [HttpPost("cross-reactivity")]
    public async Task<IActionResult> CreateCrossReactivity(
        CreateAllergyCrossReactivityRuleCommand command, CancellationToken cancellationToken)
        => await Created(sender.Send(command, cancellationToken));

    [HttpPost("dose-rules")]
    public async Task<IActionResult> CreateDoseRule(CreateMedicationDoseRuleCommand command, CancellationToken cancellationToken)
        => await Created(sender.Send(command, cancellationToken));

    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] bool includeRetired, CancellationToken cancellationToken)
        => (await sender.Send(new ExportDecisionSupportRulesQuery(includeRetired), cancellationToken)).ToActionResult(this);

    [HttpPost("import")]
    public async Task<IActionResult> Import(ImportDecisionSupportRulesCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpGet("import-batches")]
    public async Task<IActionResult> ListBatches(CancellationToken cancellationToken)
        => (await sender.Send(new ListImportBatchesQuery(), cancellationToken)).ToActionResult(this);

    [HttpPut("import-batches/{id:guid}/retire")]
    public async Task<IActionResult> RetireBatch(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new RetireImportBatchCommand(id), cancellationToken)).ToActionResult(this);

    [HttpPut("{ruleType}/{id:guid}/active")]
    public async Task<IActionResult> SetActive(
        string ruleType, Guid id, [FromBody] SetRuleActiveRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SetDecisionSupportRuleActiveCommand(ruleType, id, request.IsActive), cancellationToken))
            .ToActionResult(this);

    private async Task<IActionResult> Created(Task<Application.Common.Models.Result<Guid>> pending)
    {
        var result = await pending;

        return result.IsSuccess
            ? base.Created(string.Empty, new { id = result.Value })
            : result.ToActionResult(this);
    }
}

public sealed record SetRuleActiveRequest(bool IsActive);
