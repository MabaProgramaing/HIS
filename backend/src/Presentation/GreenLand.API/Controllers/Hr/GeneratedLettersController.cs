using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Letters.Commands.AcknowledgeGeneratedLetter;
using GreenLand.Application.Features.Hr.Letters.Commands.GenerateLetter;
using GreenLand.Application.Features.Hr.Letters.Queries.GetGeneratedLetterById;
using GreenLand.Application.Features.Hr.Letters.Queries.ListGeneratedLetters;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/generated-letters")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class GeneratedLettersController(ISender sender) : ControllerBase
{
    public sealed record AcknowledgeRequest(string SignedBy);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListGeneratedLettersQuery(employeeId, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetGeneratedLetterByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("generate")]
    [Idempotent]
    public async Task<IActionResult> Generate([FromBody] GenerateLetterCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/acknowledge")]
    public async Task<IActionResult> Acknowledge(Guid id, [FromBody] AcknowledgeRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcknowledgeGeneratedLetterCommand(id, request.SignedBy), cancellationToken);
        return result.ToActionResult(this);
    }
}
