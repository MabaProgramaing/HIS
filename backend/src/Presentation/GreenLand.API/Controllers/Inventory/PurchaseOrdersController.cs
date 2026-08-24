using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.ApprovePurchaseOrder;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CancelPurchaseOrder;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.SubmitPurchaseOrder;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderById;
using GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.ListPurchaseOrders;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Inventory;

[ApiController]
[Route("api/v{version:apiVersion}/inventory/purchase-orders")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PurchaseOrdersController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] PurchaseOrderStatus? status,
        [FromQuery] Guid? supplierId,
        [FromQuery] Guid? warehouseId,
        [FromQuery] string? search,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListPurchaseOrdersQuery(status, supplierId, warehouseId, search, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPurchaseOrderByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreatePurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/submit")]
    [Idempotent]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitPurchaseOrderCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/approve")]
    [Idempotent]
    public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApprovePurchaseOrderCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/cancel")]
    [Idempotent]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelPurchaseOrderCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
