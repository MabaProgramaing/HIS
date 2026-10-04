using GreenLand.API.Extensions;
using GreenLand.Application.Features.Shared.UiPreferences;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Shared;

/// <summary>
/// The caller's own screen preferences (HIS-070): theme (system / light / dark) and density
/// (comfortable / compact). Signed-in is the only requirement. A user who never changed anything
/// reads the defaults, so the shell has one path: read, apply, write on change.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/users/me/preferences")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class UserPreferencesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyUiPreferencesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut]
    public async Task<IActionResult> Set([FromBody] SetUiPreferencesRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetMyUiPreferencesCommand(request.Theme, request.Density), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The caller's own preferred language (HIS-230). Blank clears it back to no preference.</summary>
    [HttpGet("language")]
    public async Task<IActionResult> GetLanguage(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMyPreferredLanguageQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("language")]
    public async Task<IActionResult> SetLanguage([FromBody] SetUserLanguageRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetMyPreferredLanguageCommand(request.PreferredLanguage), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record SetUiPreferencesRequest(string Theme, string Density);

public sealed record SetUserLanguageRequest(string? PreferredLanguage);
