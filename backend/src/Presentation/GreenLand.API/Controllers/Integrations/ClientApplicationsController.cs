using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.IssueApiKey;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.RevokeApiKey;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.RotateApiKey;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.CreateClientApplication;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.SetClientApplicationAccessLimits;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.SetClientApplicationActive;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.UpdateClientApplication;
using GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListClientApplications;
using GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListGrantableScopes;
using GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListIntegrationAudit;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Integrations;

/// <summary>
/// External systems that may call this API, and their credentials (spec §97, §99). Only ever reachable
/// by a signed-in person: an API key can never manage integrations, including its own.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/integrations/client-applications")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class ClientApplicationsController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await sender.Send(new ListClientApplicationsQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>The permissions an external application may be granted.</summary>
    [HttpGet("scopes")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Scopes(CancellationToken cancellationToken) =>
        (await sender.Send(new ListGrantableScopesQuery(), cancellationToken)).ToActionResult(this);

    [HttpGet("audit")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Audit(
        [FromQuery] Guid? clientApplicationId, [FromQuery] int limit = 100, CancellationToken cancellationToken = default) =>
        (await sender.Send(new ListIntegrationAuditQuery(clientApplicationId, limit), cancellationToken)).ToActionResult(this);

    [HttpPost]
    [Idempotent]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Create(CreateClientApplicationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.IsSuccess ? Ok(new { id = result.Value }) : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new UpdateClientApplicationCommand(id, request.Description, request.Scopes), cancellationToken)).ToActionResult(this);

    /// <summary>Where the application may call from and how fast; both limit what a stolen or runaway key can do.</summary>
    [HttpPut("{id:guid}/access-limits")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetAccessLimits(Guid id, [FromBody] AccessLimitsRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new SetClientApplicationAccessLimitsCommand(id, request.AllowedIpRanges, request.RateLimitPerMinute), cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new SetClientApplicationActiveCommand(id, request.IsActive), cancellationToken)).ToActionResult(this);

    /// <summary>Issues a key. The full key is in this response and nowhere else, ever again.</summary>
    [HttpPost("{id:guid}/keys")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> IssueKey(Guid id, [FromBody] IssueKeyRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new IssueApiKeyCommand(id, request.Label, request.ExpiresInDays), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/keys/{keyId:guid}/rotate")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RotateKey(Guid id, Guid keyId, [FromBody] RotateKeyRequest? request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RotateApiKeyCommand(id, keyId, request?.GraceHours ?? 24), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/keys/{keyId:guid}/revoke")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> RevokeKey(Guid id, Guid keyId, [FromBody] RevokeKeyRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new RevokeApiKeyCommand(id, keyId, request.Reason), cancellationToken)).ToActionResult(this);

    public sealed record UpdateRequest(string? Description, IReadOnlyList<string> Scopes);

    public sealed record SetActiveRequest(bool IsActive);

    public sealed record AccessLimitsRequest(IReadOnlyList<string> AllowedIpRanges, int? RateLimitPerMinute);

    public sealed record IssueKeyRequest(string? Label, int? ExpiresInDays);

    public sealed record RotateKeyRequest(int? GraceHours);

    public sealed record RevokeKeyRequest(string Reason);
}
