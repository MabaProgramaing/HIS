using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Authorization;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Requests pharmacy raises for somebody else to decide (spec §3.2, §3.3, §6; HIS-085): a
/// non-formulary medicine, a restricted one, a change to the formulary, or the review of an override
/// that was already taken.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/authorizations")]
public sealed class PharmacyAuthorizationsController(ISender sender) : ControllerBase
{
    /// <summary>Requests for one order, or the ones the current user raised.</summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? pharmacyOrderId,
        [FromQuery] bool mineOnly,
        [FromQuery] bool openOnly,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new PharmacyAuthorizationRequestsQuery(pharmacyOrderId, mineOnly, openOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        CreatePharmacyAuthorizationRequestCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Sends a draft, or a returned request, for a decision. A resubmission is a new version.</summary>
    [HttpPost("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitPharmacyAuthorizationRequestCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Sends a submitted request back to the requester for more information. The request stays open and
    /// can be resubmitted, which makes it a new version.
    /// </summary>
    [HttpPost("{id:guid}/return")]
    public async Task<IActionResult> Return(
        Guid id, ReturnPharmacyAuthorizationRequestBody body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ReturnPharmacyAuthorizationRequestCommand(id, body.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>The reason the request is going back -- what the requester has to add.</summary>
    public sealed record ReturnPharmacyAuthorizationRequestBody(string Reason);

    /// <summary>
    /// Withdraws a request the caller raised. Only the requester may; a reviewer rejects instead.
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(
        Guid id, CancelPharmacyAuthorizationRequestBody body, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CancelPharmacyAuthorizationRequestCommand(id, body.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Why the request is being withdrawn -- a cancelled authorization has to be explicable.</summary>
    public sealed record CancelPharmacyAuthorizationRequestBody(string Reason);

    /// <summary>Sets a restriction aside now; the review is raised behind it.</summary>
    [HttpPost("emergency-override")]
    public async Task<IActionResult> EmergencyOverride(
        RecordEmergencyOverrideCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
