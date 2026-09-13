using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.Alerting;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// Who a pharmacy alert reaches (HIS-057). The rules themselves are managed on the shared Alert rules
/// page under <c>inventory/alert-rules</c>; this only answers "if this happens here, who is told".
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/alerts")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PharmacyAlertsController(ISender sender) : ControllerBase
{
    /// <summary>The roles an alertable pharmacy event is routed to, at the facility of a pharmacy location or group-wide, with how many active people that reaches.</summary>
    [HttpGet("recipients")]
    public async Task<IActionResult> Recipients(
        [FromQuery] string eventType, [FromQuery] Guid? pharmacyLocationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPharmacyAlertRecipientsQuery(eventType, pharmacyLocationId), cancellationToken);
        return result.ToActionResult(this);
    }
}
