using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.EmployeePreferences.Queries.GetOrgUnitEmployeePreferences;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>The admin-facing read side of spec §162's Employee Preferences -- see <see cref="GetOrgUnitEmployeePreferencesQuery"/>.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/employee-preferences")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class EmployeePreferencesController(ISender sender) : ControllerBase
{
    [HttpGet("by-org-unit/{orgUnitId:guid}")]
    public async Task<IActionResult> ListByOrgUnit(Guid orgUnitId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOrgUnitEmployeePreferencesQuery(orgUnitId), cancellationToken);
        return result.ToActionResult(this);
    }
}
