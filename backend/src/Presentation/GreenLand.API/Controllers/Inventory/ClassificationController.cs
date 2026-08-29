using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.Classification;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

/// <summary>
/// ABC/VED classification (spec §25).
///
/// Two axes that answer different questions, assigned by different means. <b>ABC</b> is computed from
/// what was actually consumed times what it costs, and re-running the analysis refreshes it.
/// <b>VED</b> is a clinical judgement a person makes, and no calculation may overwrite it — a cheap
/// ampoule of adrenaline is a C item by spend and Vital by consequence, and a system that let the
/// arithmetic decide would eventually let it run out.
///
/// The combination is what control policy keys on: an AV item earns tight counting and a real buffer;
/// a CD item earns neither. Treating every item alike wastes effort on the long tail and
/// under-protects the few that matter.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/inventory/classification")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ClassificationController(ISender sender) : ControllerBase
{
    /// <summary>Lists classifications, highest class and value first.</summary>
    /// <param name="abc">Restricts results to one consumption-value class.</param>
    /// <param name="ved">Restricts results to one criticality class.</param>
    /// <param name="itemId">Restricts results to one item.</param>
    /// <param name="unclassifiedOnly">Only items whose criticality nobody has judged yet.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] AbcClass? abc,
        [FromQuery] VedClass? ved,
        [FromQuery] Guid? itemId,
        [FromQuery] bool unclassifiedOnly,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListItemClassificationsQuery(abc, ved, itemId, unclassifiedOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Items whose criticality nobody has judged yet. Worth its own view: an unclassified item is
    /// treated as low-priority by every downstream policy, so a Vital item nobody marked is silently
    /// under-protected.
    /// </summary>
    [HttpGet("unclassified")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUnclassified([FromQuery] int limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetUnclassifiedItemsQuery(limit == 0 ? 100 : limit), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Runs the ABC analysis over a period. Measures consumption from issues rather than purchases:
    /// what left the shelf is what the hospital uses, and buying lags or leads it. Leaves VED alone.
    /// </summary>
    [HttpPost("abc-analysis")]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RunAbcAnalysis(RunAbcAnalysisCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Records the clinical criticality call. Separately permissioned from the analysis, because one is
    /// arithmetic anybody may re-run and the other is a judgement about what happens to a patient when
    /// this item is not there.
    /// </summary>
    [HttpPut("{itemId:guid}/ved")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetVed(Guid itemId, SetVedRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetItemVedCommand(itemId, request.Ved, request.Rationale), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SetVedRequest(VedClass Ved, string? Rationale);
}
