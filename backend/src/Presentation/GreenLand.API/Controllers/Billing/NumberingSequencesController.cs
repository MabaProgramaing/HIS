using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Billing.Numbering.Commands.CreateNumberingSequence;
using GreenLand.Application.Features.Billing.Numbering.Queries.ListNumberingSequences;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Spec §65-67 Document Numbering Engine: one sequence per document type and fiscal year, producing
/// real numbers like <c>INV-2026-000001</c>. A sequence is created here only to pre-configure a
/// custom prefix/padding/starting value ahead of time -- the first invoice of a fiscal year lazily
/// creates one with sensible defaults on its own if nobody bothers.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/numbering-sequences")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class NumberingSequencesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListNumberingSequencesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateNumberingSequenceCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }
}
