using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Consultations.Commands.AcceptConsultation;
using GreenLand.Application.Features.Emr.Consultations.Commands.CancelConsultation;
using GreenLand.Application.Features.Emr.Consultations.Commands.CompleteConsultation;
using GreenLand.Application.Features.Emr.Consultations.Commands.DeclineConsultation;
using GreenLand.Application.Features.Emr.Consultations.Commands.RequestConsultation;
using GreenLand.Application.Features.Emr.Consultations.Queries.ListConsultationsForPatient;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Application.Features.Emr.Consultations.Queries.GetPendingConsultationWorklist;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/consultations")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ConsultationsController(ISender sender) : ControllerBase
{
    [HttpGet("pending-worklist")]
    public async Task<IActionResult> GetPendingWorklist(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPendingConsultationWorklistQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId, [FromQuery] ConsultationStatus? status, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListConsultationsForPatientQuery(patientId, status, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> RequestConsultation(RequestConsultationCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/accept")]
    public async Task<IActionResult> Accept(Guid id, [FromBody] AcceptConsultationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcceptConsultationCommand(id, request.ConsultantId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] CompleteConsultationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CompleteConsultationCommand(id, request.Response, request.Recommendations, request.FollowUpInstructions), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/decline")]
    public async Task<IActionResult> Decline(Guid id, [FromBody] ConsultationReasonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeclineConsultationCommand(id, request.Reason, request.ReasonItemId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] ConsultationReasonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelConsultationCommand(id, request.Reason, request.ReasonItemId), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record AcceptConsultationRequest(Guid ConsultantId);

public sealed record CompleteConsultationRequest(string Response, string? Recommendations, string? FollowUpInstructions);

public sealed record ConsultationReasonRequest(string Reason, Guid? ReasonItemId = null);
