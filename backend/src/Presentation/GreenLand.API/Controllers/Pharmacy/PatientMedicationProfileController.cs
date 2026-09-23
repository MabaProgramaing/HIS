using GreenLand.API.Extensions;
using GreenLand.Application.Features.Pharmacy.PatientProfile;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Pharmacy;

/// <summary>
/// The patient medication profile (HIS-065): one page per patient -- flags, the HIS-055 parameters
/// card, the orders still in the pipeline, and a timeline of everything pharmacy did for them.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/pharmacy/patients")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class PatientMedicationProfileController(ISender sender) : ControllerBase
{
    /// <param name="kinds">Timeline kinds to keep (order, verification, clarification, dispense, delivery, reversal, return, intervention); all when omitted.</param>
    [HttpGet("{patientId:guid}/profile")]
    public async Task<IActionResult> Profile(
        Guid patientId,
        [FromQuery] string[]? kinds,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetPatientMedicationProfileQuery(
                patientId,
                kinds is { Length: > 0 } ? kinds : null,
                fromDate,
                toDate,
                pageNumber == 0 ? 1 : pageNumber,
                pageSize == 0 ? 50 : pageSize),
            cancellationToken);
        return result.ToActionResult(this);
    }
}
