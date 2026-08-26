using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.StaffingPools.Commands.AddStaffingPoolEligibleDepartment;
using GreenLand.Application.Features.Hr.StaffingPools.Commands.AddStaffingPoolMember;
using GreenLand.Application.Features.Hr.StaffingPools.Commands.CreateStaffingPool;
using GreenLand.Application.Features.Hr.StaffingPools.Commands.RemoveStaffingPoolEligibleDepartment;
using GreenLand.Application.Features.Hr.StaffingPools.Commands.RemoveStaffingPoolMember;
using GreenLand.Application.Features.Hr.StaffingPools.Commands.SetStaffingPoolActive;
using GreenLand.Application.Features.Hr.StaffingPools.Queries.GetStaffingPoolById;
using GreenLand.Application.Features.Hr.StaffingPools.Queries.ListEligibleForDepartment;
using GreenLand.Application.Features.Hr.StaffingPools.Queries.ListStaffingPools;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Staffing/float pools (spec §163) -- e.g. a Nursing Float Pool whose members can be assigned across eligible departments per their real Qualifications/Competency/Credentials.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/staffing-pools")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class StaffingPoolsController(ISender sender) : ControllerBase
{
    public sealed record SetActiveRequest(bool IsActive);

    public sealed record AddMemberRequest(Guid EmployeeId);

    public sealed record AddEligibleDepartmentRequest(Guid OrgUnitId);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool? isActive, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListStaffingPoolsQuery(isActive, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetStaffingPoolByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateStaffingPoolCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetStaffingPoolActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/members")]
    public async Task<IActionResult> AddMember(Guid id, [FromBody] AddMemberRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AddStaffingPoolMemberCommand(id, request.EmployeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("members/{memberId:guid}")]
    public async Task<IActionResult> RemoveMember(Guid memberId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveStaffingPoolMemberCommand(memberId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/eligible-departments")]
    public async Task<IActionResult> AddEligibleDepartment(Guid id, [FromBody] AddEligibleDepartmentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AddStaffingPoolEligibleDepartmentCommand(id, request.OrgUnitId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("eligible-departments/{eligibleDepartmentId:guid}")]
    public async Task<IActionResult> RemoveEligibleDepartment(Guid eligibleDepartmentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveStaffingPoolEligibleDepartmentCommand(eligibleDepartmentId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/eligible-for-department/{orgUnitId:guid}")]
    public async Task<IActionResult> ListEligibleForDepartment(Guid id, Guid orgUnitId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListEligibleForDepartmentQuery(id, orgUnitId), cancellationToken);
        return result.ToActionResult(this);
    }
}
