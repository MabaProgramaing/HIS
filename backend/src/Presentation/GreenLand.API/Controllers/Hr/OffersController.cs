using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Offers.Commands.AcceptOffer;
using GreenLand.Application.Features.Hr.Offers.Commands.ApproveOffer;
using GreenLand.Application.Features.Hr.Offers.Commands.CreateOffer;
using GreenLand.Application.Features.Hr.Offers.Commands.DeclineOffer;
using GreenLand.Application.Features.Hr.Offers.Commands.ReviseOffer;
using GreenLand.Application.Features.Hr.Offers.Commands.SendOffer;
using GreenLand.Application.Features.Hr.Offers.Commands.SubmitOfferForApproval;
using GreenLand.Application.Features.Hr.Offers.Commands.WithdrawOffer;
using GreenLand.Application.Features.Hr.Offers.Queries.GetOfferById;
using GreenLand.Application.Features.Hr.Offers.Queries.ListOffersByApplication;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/offers")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class OffersController(ISender sender) : ControllerBase
{
    public sealed record ApproveRequest(Guid ApprovedByEmployeeId);

    public sealed record ReasonRequest(string? Reason);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid applicationId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListOffersByApplicationQuery(applicationId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOfferByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateOfferCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/revise")]
    [Idempotent]
    public async Task<IActionResult> Revise(Guid id, [FromBody] ReviseOfferCommand command, CancellationToken cancellationToken)
    {
        if (id != command.OfferId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/submit")]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitOfferForApprovalCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveOfferCommand(id, request.ApprovedByEmployeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/send")]
    public async Task<IActionResult> Send(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SendOfferCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/accept")]
    public async Task<IActionResult> Accept(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AcceptOfferCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/decline")]
    public async Task<IActionResult> Decline(Guid id, [FromBody] ReasonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeclineOfferCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/withdraw")]
    public async Task<IActionResult> Withdraw(Guid id, [FromBody] ReasonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new WithdrawOfferCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}
