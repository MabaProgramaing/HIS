using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.PublicHolidays.Commands.CreatePublicHoliday;
using GreenLand.Application.Features.Hr.PublicHolidays.Commands.SetPublicHolidayActive;
using GreenLand.Application.Features.Hr.PublicHolidays.Commands.UpdatePublicHoliday;
using GreenLand.Application.Features.Hr.PublicHolidays.Queries.ListPublicHolidays;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/public-holidays")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PublicHolidaysController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? facilityId,
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        var query = new ListPublicHolidaysQuery(facilityId, dateFrom, dateTo, includeInactive);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreatePublicHolidayCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePublicHolidayCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetPublicHolidayActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }
}
