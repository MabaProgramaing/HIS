using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Referrals.Commands.AcceptReferral;
using GreenLand.Application.Features.Emr.Referrals.Commands.CancelReferral;
using GreenLand.Application.Features.Emr.Referrals.Commands.CompleteReferral;
using GreenLand.Application.Features.Emr.Referrals.Commands.CreateReferral;
using GreenLand.Application.Features.Emr.Referrals.Commands.DeclineReferral;
using GreenLand.Application.Features.Emr.Referrals.Queries.GetPendingReferralWorklist;
using GreenLand.Application.Features.Emr.Referrals.Queries.ListReferralsForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/referrals")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ReferralsController(ISender sender) : ControllerBase
{
    [HttpGet("pending-worklist")]
    public async Task<IActionResult> GetPendingWorklist(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPendingReferralWorklistQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId, [FromQuery] ReferralStatus? status, [FromQuery] Guid? afterId, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListReferralsForPatientQuery(patientId, status, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateReferralCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/accept")]
    public async Task<IActionResult> Accept(Guid id, [FromBody] AcceptReferralRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcceptReferralCommand(id, request.ReceivingProviderId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] CompleteReferralRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteReferralCommand(id, request.Outcome), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/decline")]
    public async Task<IActionResult> Decline(Guid id, [FromBody] ReferralReasonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeclineReferralCommand(id, request.Reason, request.ReasonItemId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] ReferralReasonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelReferralCommand(id, request.Reason, request.ReasonItemId), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record AcceptReferralRequest(Guid? ReceivingProviderId);

public sealed record CompleteReferralRequest(string Outcome);

public sealed record ReferralReasonRequest(string Reason, Guid? ReasonItemId = null);
