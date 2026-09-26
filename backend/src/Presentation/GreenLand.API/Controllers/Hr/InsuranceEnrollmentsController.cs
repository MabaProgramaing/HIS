using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Insurance.Commands.AddInsuranceEnrollmentDependent;
using GreenLand.Application.Features.Hr.Insurance.Commands.ApproveInsuranceEnrollment;
using GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsuranceEnrollment;
using GreenLand.Application.Features.Hr.Insurance.Commands.RejectInsuranceEnrollment;
using GreenLand.Application.Features.Hr.Insurance.Commands.RemoveInsuranceEnrollmentDependent;
using GreenLand.Application.Features.Hr.Insurance.Commands.SetInsuranceCardNumber;
using GreenLand.Application.Features.Hr.Insurance.Commands.TerminateInsuranceEnrollment;
using GreenLand.Application.Features.Hr.Insurance.Queries.GetInsuranceEnrollmentById;
using GreenLand.Application.Features.Hr.Insurance.Queries.ListInsuranceEnrollments;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/insurance-enrollments")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class InsuranceEnrollmentsController(ISender sender) : ControllerBase
{
    public sealed record ApproveRequest(Guid ApproverId, string? CardNumber);

    public sealed record RejectRequest(string Reason);

    public sealed record TerminateRequest(DateOnly EndDate, string? Reason);

    public sealed record CardNumberRequest(string CardNumber);

    public sealed record DependentRequest(Guid DependentId);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId, [FromQuery] InsuranceEnrollmentStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListInsuranceEnrollmentsQuery(employeeId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetInsuranceEnrollmentByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateInsuranceEnrollmentCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveInsuranceEnrollmentCommand(id, request.ApproverId, request.CardNumber), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RejectInsuranceEnrollmentCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/terminate")]
    public async Task<IActionResult> Terminate(Guid id, [FromBody] TerminateRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new TerminateInsuranceEnrollmentCommand(id, request.EndDate, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/card-number")]
    public async Task<IActionResult> SetCardNumber(Guid id, [FromBody] CardNumberRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetInsuranceCardNumberCommand(id, request.CardNumber), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/dependents")]
    public async Task<IActionResult> AddDependent(Guid id, [FromBody] DependentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new AddInsuranceEnrollmentDependentCommand(id, request.DependentId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("{id:guid}/dependents/{dependentId:guid}")]
    public async Task<IActionResult> RemoveDependent(Guid id, Guid dependentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RemoveInsuranceEnrollmentDependentCommand(id, dependentId), cancellationToken);
        return result.ToActionResult(this);
    }
}
