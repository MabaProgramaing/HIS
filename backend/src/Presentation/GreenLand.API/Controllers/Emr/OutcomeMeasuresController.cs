using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.OutcomeMeasures;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

/// <summary>
/// Standardized rehabilitation outcome measures (FIM, Berg, Barthel, TUG): the fixed instrument definitions,
/// a patient's scores over an admission, and which instruments the hospital offers.
/// </summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/outcome-measures")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class OutcomeMeasuresController(ISender sender) : ControllerBase
{
    [HttpGet("instruments")]
    public async Task<IActionResult> Instruments(CancellationToken cancellationToken)
        => (await sender.Send(new ListOutcomeInstrumentsQuery(), cancellationToken)).ToActionResult(this);

    [HttpPut("instruments/{code}/active")]
    public async Task<IActionResult> SetActive(string code, [FromBody] SetOutcomeInstrumentActiveRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new SetOutcomeInstrumentActiveCommand(code, request.IsActive), cancellationToken)).ToActionResult(this);

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ForPatient(Guid patientId, CancellationToken cancellationToken)
        => (await sender.Send(new ListPatientOutcomeMeasuresQuery(patientId), cancellationToken)).ToActionResult(this);

    [HttpPost]
    public async Task<IActionResult> Record(RecordOutcomeMeasureCommand command, CancellationToken cancellationToken)
        => (await sender.Send(command, cancellationToken)).ToActionResult(this);

    [HttpPut("{id:guid}/entered-in-error")]
    public async Task<IActionResult> EnteredInError(Guid id, [FromBody] OutcomeMeasureEnteredInErrorRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new MarkOutcomeMeasureEnteredInErrorCommand(id, request.ReasonItemId), cancellationToken)).ToActionResult(this);
}

public sealed record SetOutcomeInstrumentActiveRequest(bool IsActive);

public sealed record OutcomeMeasureEnteredInErrorRequest(Guid ReasonItemId);
