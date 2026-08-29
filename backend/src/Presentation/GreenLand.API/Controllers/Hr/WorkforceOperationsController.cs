using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.WorkforceOperations.Queries.GetWorkforceOperationsDashboard;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/workforce-operations")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkforceOperationsController(ISender sender) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard([FromQuery] Guid? facilityId, [FromQuery] Guid? orgUnitId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetWorkforceOperationsDashboardQuery(facilityId, orgUnitId), cancellationToken);
        return result.ToActionResult(this);
    }
}
