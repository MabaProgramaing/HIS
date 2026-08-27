using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Queries.GetWorkforcePlanningSummary;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Workforce Planning (spec §86) -- current vs. required headcount/FTE, vacancies, turnover,
/// absence, overtime, retirement risk, and labor cost per org unit.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/workforce-planning")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class WorkforcePlanningController(ISender sender) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(
        [FromQuery] DateOnly periodStart,
        [FromQuery] DateOnly periodEnd,
        [FromQuery] Guid? facilityId,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] int retirementAge,
        [FromQuery] int retirementRiskWindowYears,
        CancellationToken cancellationToken)
    {
        var query = new GetWorkforcePlanningSummaryQuery(
            periodStart, periodEnd, facilityId, orgUnitId,
            retirementAge == 0 ? 60 : retirementAge,
            retirementRiskWindowYears == 0 ? 5 : retirementRiskWindowYears);

        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}
