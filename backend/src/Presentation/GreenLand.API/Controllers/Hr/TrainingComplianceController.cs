using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.Training.Queries.GetExpiringMandatoryTrainings;
using GreenLand.Application.Features.Hr.Training.Queries.GetTrainingComplianceMatrix;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/training-compliance")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class TrainingComplianceController(ISender sender) : ControllerBase
{
    [HttpGet("expiring-mandatory")]
    public async Task<IActionResult> ExpiringMandatory(
        [FromQuery] int daysAhead = 90, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetExpiringMandatoryTrainingsQuery(daysAhead, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("matrix")]
    public async Task<IActionResult> Matrix(
        [FromQuery] Guid? orgUnitId, [FromQuery] Guid? facilityId,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetTrainingComplianceMatrixQuery(orgUnitId, facilityId, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }
}
