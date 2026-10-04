using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Benefits.Commands.CancelBenefitEnrollment;
using GreenLand.Application.Features.Hr.Benefits.Commands.CreateBenefitPlan;
using GreenLand.Application.Features.Hr.Benefits.Commands.EnrollBenefit;
using GreenLand.Application.Features.Hr.Benefits.Commands.SetBenefitPlanActive;
using GreenLand.Application.Features.Hr.Benefits.Commands.TerminateBenefitEnrollment;
using GreenLand.Application.Features.Hr.Benefits.Commands.UpdateBenefitPlan;
using GreenLand.Application.Features.Hr.Benefits.Queries.GetBenefitEnrollmentById;
using GreenLand.Application.Features.Hr.Benefits.Queries.ListBenefitEnrollments;
using GreenLand.Application.Features.Hr.Benefits.Queries.ListBenefitPlans;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/benefits")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class BenefitsController(ISender sender) : ControllerBase
{
    public sealed record ActiveRequest(bool IsActive);

    public sealed record TerminateRequest(DateOnly EffectiveTo, string? Reason);

    public sealed record CancelRequest(string? Reason);

    [HttpGet("plans")]
    public async Task<IActionResult> ListPlans(
        [FromQuery] BenefitPlanType? planType, [FromQuery] bool? isActive,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListBenefitPlansQuery(planType, isActive, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("plans")]
    [Idempotent]
    public async Task<IActionResult> CreatePlan(CreateBenefitPlanCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("plans/{id:guid}")]
    public async Task<IActionResult> UpdatePlan(Guid id, [FromBody] UpdatePlanRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateBenefitPlanCommand(id, request.Name, request.EmployerCost, request.EmployeeCost, request.Description, request.AllowsDependents), cancellationToken);
        return result.ToActionResult(this);
    }

    public sealed record UpdatePlanRequest(string Name, decimal EmployerCost, decimal EmployeeCost, string? Description, bool AllowsDependents);

    [HttpPut("plans/{id:guid}/active")]
    public async Task<IActionResult> SetPlanActive(Guid id, [FromBody] ActiveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetBenefitPlanActiveCommand(id, request.IsActive), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("enrollments")]
    public async Task<IActionResult> ListEnrollments(
        [FromQuery] Guid? employeeId, [FromQuery] BenefitEnrollmentStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListBenefitEnrollmentsQuery(employeeId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("enrollments/{id:guid}")]
    public async Task<IActionResult> GetEnrollmentById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetBenefitEnrollmentByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("enrollments")]
    [Idempotent]
    public async Task<IActionResult> Enroll(EnrollBenefitCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("enrollments/{id:guid}/terminate")]
    public async Task<IActionResult> TerminateEnrollment(Guid id, [FromBody] TerminateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new TerminateBenefitEnrollmentCommand(id, request.EffectiveTo, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("enrollments/{id:guid}/cancel")]
    public async Task<IActionResult> CancelEnrollment(Guid id, [FromBody] CancelRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelBenefitEnrollmentCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}
