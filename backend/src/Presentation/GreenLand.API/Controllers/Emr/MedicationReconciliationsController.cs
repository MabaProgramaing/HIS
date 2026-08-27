using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.MedicationReconciliations.Commands.PerformMedicationReconciliation;
using GreenLand.Application.Features.Emr.MedicationReconciliations.Queries.ListMedicationReconciliationsForPatient;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/medication-reconciliations")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class MedicationReconciliationsController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(Guid patientId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListMedicationReconciliationsForPatientQuery(patientId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Perform(PerformMedicationReconciliationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }
}
