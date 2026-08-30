using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.OrderSets.Commands;
using GreenLand.Application.Features.Emr.OrderSets.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/order-sets")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class OrderSetsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool includeUnpublished, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListOrderSetsQuery(includeUnpublished), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("favourites")]
    public async Task<IActionResult> ListFavourites(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListOrderFavouritesQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOrderSetByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> CreateDraft(CreateOrderSetDraftCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateDraft(Guid id, [FromBody] UpdateOrderSetDraftCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/items")]
    public async Task<IActionResult> AddItem(Guid id, [FromBody] AddOrderSetItemRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new AddOrderSetItemCommand(
                id, request.OrderType, request.DefaultPriority, request.LabTestDefinitionId,
                request.RadiologyStudyDefinitionId, request.ProcedureDefinitionId, request.OrderableName,
                request.DefaultInstructions, request.SelectedByDefault),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}/items/{itemId:guid}")]
    public async Task<IActionResult> RemoveItem(Guid id, Guid itemId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveOrderSetItemCommand(id, itemId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new PublishOrderSetCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/retire")]
    public async Task<IActionResult> Retire(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RetireOrderSetCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/revise")]
    public async Task<IActionResult> Revise(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReviseOrderSetCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("favourites")]
    public async Task<IActionResult> AddFavourite(AddOrderFavouriteCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("favourites/{id:guid}")]
    public async Task<IActionResult> RemoveFavourite(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveOrderFavouriteCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record AddOrderSetItemRequest(
    Domain.Entities.Emr.OrderType OrderType,
    Domain.Entities.Emr.OrderPriority DefaultPriority,
    Guid? LabTestDefinitionId,
    Guid? RadiologyStudyDefinitionId,
    Guid? ProcedureDefinitionId,
    string? OrderableName,
    string? DefaultInstructions,
    bool SelectedByDefault);
