using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.StaffDirectory.Queries.GetDirectReports;
using GreenLand.Application.Features.Hr.StaffDirectory.Queries.SearchStaffDirectory;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/staff-directory")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class StaffDirectoryController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] string? search,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] Guid? jobId,
        [FromQuery] Guid? facilityId,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new SearchStaffDirectoryQuery(search, orgUnitId, jobId, facilityId, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 50 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{employeeId:guid}/direct-reports")]
    public async Task<IActionResult> GetDirectReports(Guid employeeId, [FromQuery] DateOnly? asOfDate, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetDirectReportsQuery(employeeId, asOfDate), cancellationToken);
        return result.ToActionResult(this);
    }
}
