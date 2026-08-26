using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Dashboard.Queries.GetEmrDashboard;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/dashboard")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class EmrDashboardController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEmrDashboardQuery(), cancellationToken);
        return result.ToActionResult(this);
    }
}
