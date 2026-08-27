using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.ClinicalOrders.Commands.AdvanceClinicalOrderStatus;
using GreenLand.Application.Features.Emr.ClinicalOrders.Commands.CancelClinicalOrder;
using GreenLand.Application.Features.Emr.ClinicalOrders.Commands.DiscontinueClinicalOrder;
using GreenLand.Application.Features.Emr.ClinicalOrders.Commands.PlaceClinicalOrder;
using GreenLand.Application.Features.Emr.ClinicalOrders.Queries.ListClinicalOrdersForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/orders")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ClinicalOrdersController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId,
        [FromQuery] OrderType? orderType,
        [FromQuery] OrderStatus? status,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListClinicalOrdersForPatientQuery(patientId, orderType, status, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Place(PlaceClinicalOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> AdvanceStatus(Guid id, [FromBody] AdvanceOrderStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AdvanceClinicalOrderStatusCommand(id, request.TargetStatus), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] OrderReasonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelClinicalOrderCommand(id, request.Reason, request.ReasonItemId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/discontinue")]
    public async Task<IActionResult> Discontinue(Guid id, [FromBody] OrderReasonRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DiscontinueClinicalOrderCommand(id, request.Reason, request.ReasonItemId), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record AdvanceOrderStatusRequest(OrderStatus TargetStatus);

public sealed record OrderReasonRequest(string Reason, Guid? ReasonItemId = null);
