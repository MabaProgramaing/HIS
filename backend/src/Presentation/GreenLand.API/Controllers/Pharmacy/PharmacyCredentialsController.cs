using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Credentials;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Who may do pharmacy work, and why not (spec §42; HIS-098). The licence is HR's record; this is
/// what pharmacy does about it.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/credentials")]
public sealed class PharmacyCredentialsController(ISender sender) : ControllerBase
{
    /// <summary>Everyone who may verify, with their licence and any block against them.</summary>
    [HttpGet]
    public async Task<IActionResult> Board([FromQuery] bool blockedOnly, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PharmacyCredentialBoardQuery(blockedOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Suspends somebody from pharmacy work, with the reason.</summary>
    [HttpPost("suspensions")]
    public async Task<IActionResult> Suspend(SuspendRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SuspendPharmacyUserCommand(request.AppUserId, request.Reason, request.EffectiveFrom), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>Lifts a suspension — a renewed licence, a rehire. The reason is required.</summary>
    [HttpPost("suspensions/{id:guid}/lift")]
    public async Task<IActionResult> Lift(Guid id, LiftRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LiftPharmacySuspensionCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record SuspendRequest(Guid AppUserId, string Reason, DateOnly? EffectiveFrom);

    public sealed record LiftRequest(string Reason);
}
