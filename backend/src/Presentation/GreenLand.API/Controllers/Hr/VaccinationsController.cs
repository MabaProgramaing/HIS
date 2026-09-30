using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Vaccination.Commands.CreateVaccinationRecord;
using GreenLand.Application.Features.Hr.Vaccination.Commands.RecordVaccinationTiterResult;
using GreenLand.Application.Features.Hr.Vaccination.Queries.GetExpiringVaccinations;
using GreenLand.Application.Features.Hr.Vaccination.Queries.ListVaccinationRecords;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/vaccinations")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class VaccinationsController(ISender sender) : ControllerBase
{
    public sealed record CreateRequest(
        Guid EmployeeId, string VaccineName, int DoseNumber, DateOnly DateAdministered, string? AdministeredBy,
        string? BatchLotNumber, DateOnly? BoosterDueDate, string? Notes);

    public sealed record TiterResultRequest(string TiterResult, ImmunityStatus ImmunityStatus);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new ListVaccinationRecordsQuery(employeeId, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("expiring")]
    public async Task<IActionResult> Expiring(
        [FromQuery] int daysAhead, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new GetExpiringVaccinationsQuery(daysAhead == 0 ? 90 : daysAhead, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create([FromBody] CreateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CreateVaccinationRecordCommand(
                request.EmployeeId, request.VaccineName, request.DoseNumber, request.DateAdministered,
                request.AdministeredBy, request.BatchLotNumber, request.BoosterDueDate, request.Notes),
            cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/titer-result")]
    public async Task<IActionResult> RecordTiterResult(Guid id, [FromBody] TiterResultRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RecordVaccinationTiterResultCommand(id, request.TiterResult, request.ImmunityStatus), cancellationToken);
        return result.ToActionResult(this);
    }
}
