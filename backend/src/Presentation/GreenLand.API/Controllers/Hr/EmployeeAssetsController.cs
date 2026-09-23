using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Assets.Commands.IssueEmployeeAsset;
using GreenLand.Application.Features.Hr.Assets.Commands.RecordAssetReturn;
using GreenLand.Application.Features.Hr.Assets.Queries.GetEmployeeAssetById;
using GreenLand.Application.Features.Hr.Assets.Queries.ListEmployeeAssets;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Spec §95 Asset Assignment: issuing and tracking employee equipment (laptops, badges, vehicles, etc.).</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/employee-assets")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class EmployeeAssetsController(ISender sender) : ControllerBase
{
    public sealed record ReturnRequest(DateOnly ReturnDate, AssetCondition ReturnCondition, string? Notes);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] AssetType? assetType, [FromQuery] EmployeeAssetStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListEmployeeAssetsQuery(employeeId, assetType, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEmployeeAssetByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Issue(IssueEmployeeAssetCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/return")]
    public async Task<IActionResult> RecordReturn(Guid id, [FromBody] ReturnRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new RecordAssetReturnCommand(id, request.ReturnDate, request.ReturnCondition, request.Notes), cancellationToken);

        return result.ToActionResult(this);
    }
}
