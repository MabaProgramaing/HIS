using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Governance;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Break-glass access to a medication profile (spec §47; HIS-099): reading the chart of a patient
/// pharmacy has no order for is allowed, recorded, time-boxed and reviewed.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/break-glass")]
public sealed class PharmacyBreakGlassController(ISender sender) : ControllerBase
{
    /// <summary>The accesses waiting for somebody to read the reason.</summary>
    [HttpGet]
    public async Task<IActionResult> Review(
        [FromQuery] bool unreviewedOnly = true, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new BreakGlassReviewQuery(unreviewedOnly), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Opens a profile with a reason. The reason is what makes the review possible.</summary>
    [HttpPost]
    public async Task<IActionResult> Open(OpenRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new OpenBreakGlassAccessCommand(request.PatientId, request.Reason, request.ReasonItemId), cancellationToken);

        return result.ToActionResult(this);
    }

    /// <summary>The safety officer's verdict. Anything but "appropriate" needs a note.</summary>
    [HttpPost("{id:guid}/review")]
    public async Task<IActionResult> Decide(Guid id, ReviewRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new ReviewBreakGlassAccessCommand(id, request.Outcome, request.Note), cancellationToken);

        return result.ToActionResult(this);
    }

    public sealed record OpenRequest(Guid PatientId, string Reason, Guid? ReasonItemId);

    public sealed record ReviewRequest(BreakGlassReviewOutcome Outcome, string? Note);
}

/// <summary>Whether pharmacy's messages are moving (spec §51; HIS-099).</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/pharmacy/diagnostics")]
public sealed class PharmacyDiagnosticsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PharmacyDiagnosticsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }
}
