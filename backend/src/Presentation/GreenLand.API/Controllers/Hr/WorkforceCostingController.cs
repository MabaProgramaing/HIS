using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.WorkforceCosting.Queries.GetWorkforceCostingReport;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Workforce Costing (spec §89) -- salary, overtime, allowance, insurance, employer contribution,
/// benefit, and training cost per department/cost center.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/workforce-costing")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkforceCostingController(ISender sender) : ControllerBase
{
    [HttpGet("report")]
    public async Task<IActionResult> GetReport(
        [FromQuery] DateOnly periodStart,
        [FromQuery] DateOnly periodEnd,
        [FromQuery] Guid? facilityId,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] Guid? costCenterId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetWorkforceCostingReportQuery(periodStart, periodEnd, facilityId, orgUnitId, costCenterId), cancellationToken);
        return result.ToActionResult(this);
    }
}
