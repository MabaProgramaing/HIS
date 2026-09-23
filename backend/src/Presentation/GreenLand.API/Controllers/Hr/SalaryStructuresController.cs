using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.SalaryStructures.Commands.AdvanceSalaryStep;
using GreenLand.Application.Features.Hr.SalaryStructures.Commands.CreateSalaryBand;
using GreenLand.Application.Features.Hr.SalaryStructures.Commands.CreateSalaryStep;
using GreenLand.Application.Features.Hr.SalaryStructures.Commands.SetSalaryBandActive;
using GreenLand.Application.Features.Hr.SalaryStructures.Commands.SetSalaryStepActive;
using GreenLand.Application.Features.Hr.SalaryStructures.Commands.UpdateSalaryBand;
using GreenLand.Application.Features.Hr.SalaryStructures.Commands.UpdateSalaryStepAmount;
using GreenLand.Application.Features.Hr.SalaryStructures.Queries.GetEmployeeCompensationSummary;
using GreenLand.Application.Features.Hr.SalaryStructures.Queries.ListSalaryBands;
using GreenLand.Application.Features.Hr.SalaryStructures.Queries.ListSalarySteps;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/salary-structures")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class SalaryStructuresController(ISender sender) : ControllerBase
{
    public sealed record ActiveRequest(bool IsActive);

    [HttpGet("bands")]
    public async Task<IActionResult> ListBands(
        [FromQuery] Guid? jobGradeId, [FromQuery] Guid? facilityId, [FromQuery] bool? isActive,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListSalaryBandsQuery(jobGradeId, facilityId, isActive, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("bands")]
    [Idempotent]
    public async Task<IActionResult> CreateBand(CreateSalaryBandCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("bands/{id:guid}")]
    public async Task<IActionResult> UpdateBand(Guid id, [FromBody] UpdateBandRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateSalaryBandCommand(id, request.MinSalary, request.MidSalary, request.MaxSalary), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record UpdateBandRequest(decimal MinSalary, decimal MidSalary, decimal MaxSalary);

    [HttpPut("bands/{id:guid}/active")]
    public async Task<IActionResult> SetBandActive(Guid id, [FromBody] ActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetSalaryBandActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("bands/{bandId:guid}/steps")]
    public async Task<IActionResult> ListSteps(Guid bandId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListSalaryStepsQuery(bandId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("steps")]
    [Idempotent]
    public async Task<IActionResult> CreateStep(CreateSalaryStepCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("steps/{id:guid}/amount")]
    public async Task<IActionResult> UpdateStepAmount(Guid id, [FromBody] UpdateStepAmountRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateSalaryStepAmountCommand(id, request.Amount), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record UpdateStepAmountRequest(decimal Amount);

    [HttpPut("steps/{id:guid}/active")]
    public async Task<IActionResult> SetStepActive(Guid id, [FromBody] ActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetSalaryStepActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("employees/{employeeId:guid}/summary")]
    public async Task<IActionResult> GetEmployeeSummary(Guid employeeId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEmployeeCompensationSummaryQuery(employeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("employees/{employeeId:guid}/advance-step")]
    public async Task<IActionResult> AdvanceStep(Guid employeeId, [FromBody] AdvanceStepRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AdvanceSalaryStepCommand(employeeId, request.NewContractNumber), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record AdvanceStepRequest(string NewContractNumber);
}
