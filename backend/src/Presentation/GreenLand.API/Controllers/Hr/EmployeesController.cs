using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetEmployeeCredentialCompliance;
using GreenLand.Application.Features.Hr.Employees.Commands.HireEmployee;
using GreenLand.Application.Features.Hr.Employees.Commands.LinkEmployeeAppUser;
using GreenLand.Application.Features.Hr.Employees.Commands.RehireEmployee;
using GreenLand.Application.Features.Hr.Employees.Commands.SetEmployeeActive;
using GreenLand.Application.Features.Hr.Employees.Commands.SetEmployeeStatus;
using GreenLand.Application.Features.Hr.Employees.Commands.TransferEmployee;
using GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeeBankingInfo;
using GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeeContactInfo;
using GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeePersonalInfo;
using GreenLand.Application.Features.Hr.Employees.Queries.FindDuplicateEmployees;
using GreenLand.Application.Features.Hr.Employees.Queries.GetEmployee360Timeline;
using GreenLand.Application.Features.Hr.Employees.Queries.GetEmployeeById;
using GreenLand.Application.Features.Hr.Employees.Queries.GetPhysicianClinicalStatus;
using GreenLand.Application.Features.Hr.Employees.Queries.ListEmployees;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/employees")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class EmployeesController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? facilityId,
        [FromQuery] Guid? orgUnitId,
        [FromQuery] string? search,
        [FromQuery] bool includeInactive,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListEmployeesQuery(
            facilityId, orgUnitId, search, includeInactive, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEmployeeByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/duplicate-candidates")]
    public async Task<IActionResult> FindDuplicateEmployees(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new FindDuplicateEmployeesQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("duplicate-candidates")]
    public async Task<IActionResult> ProbeDuplicateEmployees(
        [FromQuery] string? nationalId, [FromQuery] string? passportNumber, [FromQuery] string? firstName,
        [FromQuery] string? lastName, [FromQuery] DateOnly? dateOfBirth, [FromQuery] string? phoneNumber, [FromQuery] string? email,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new FindDuplicateEmployeesQuery(null, nationalId, passportNumber, firstName, lastName, dateOfBirth, phoneNumber, email),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Hire(HireEmployeeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPost("rehire")]
    [Idempotent]
    public async Task<IActionResult> Rehire(RehireEmployeeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/personal-info")]
    public async Task<IActionResult> UpdatePersonalInfo(
        Guid id, [FromBody] UpdateEmployeePersonalInfoCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/contact-info")]
    public async Task<IActionResult> UpdateContactInfo(
        Guid id, [FromBody] UpdateEmployeeContactInfoCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/banking-info")]
    public async Task<IActionResult> UpdateBankingInfo(
        Guid id, [FromBody] UpdateEmployeeBankingInfoCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/transfer")]
    public async Task<IActionResult> Transfer(Guid id, [FromBody] TransferEmployeeCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, [FromBody] SetEmployeeStatusCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetEmployeeActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Real consumer #2 of the Business Rule Engine (spec §101) -- see
    /// <c>GetEmployeeCredentialComplianceQueryHandler</c>.</summary>
    [HttpGet("{id:guid}/credential-compliance")]
    public async Task<IActionResult> GetCredentialCompliance(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEmployeeCredentialComplianceQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>HIS/EMR integration (spec §131/§132) -- the employee's specialty/status/clinical-privilege
    /// data that EMR consults in-process via <c>IPhysicianClinicalStatusProvider</c> before opening an
    /// encounter under this employee as provider (see <c>OpenEncounterCommandHandler</c>).</summary>
    [HttpGet("{id:guid}/clinical-status")]
    public async Task<IActionResult> GetClinicalStatus(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPhysicianClinicalStatusQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Employee 360 Timeline (spec §231) -- see <c>GetEmployee360TimelineQueryHandler</c>.</summary>
    [HttpGet("{id:guid}/timeline")]
    public async Task<IActionResult> GetTimeline(
        Guid id, [FromQuery] DateOnly? fromDate, [FromQuery] DateOnly? toDate, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEmployee360TimelineQuery(id, fromDate, toDate), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/app-user")]
    public async Task<IActionResult> LinkAppUser(Guid id, [FromBody] LinkAppUserRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new LinkEmployeeAppUserCommand(id, request.AppUserId), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record LinkAppUserRequest(Guid? AppUserId);
}
