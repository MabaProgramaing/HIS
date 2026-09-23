using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Training.Enrollments.Commands.CancelEnrollment;
using GreenLand.Application.Features.Hr.Training.Enrollments.Commands.EnrollEmployee;
using GreenLand.Application.Features.Hr.Training.Enrollments.Commands.MarkEnrollmentCompleted;
using GreenLand.Application.Features.Hr.Training.Enrollments.Commands.MarkEnrollmentFailed;
using GreenLand.Application.Features.Hr.Training.Enrollments.Commands.MarkEnrollmentNoShow;
using GreenLand.Application.Features.Hr.Training.Enrollments.Queries.GetEnrollmentById;
using GreenLand.Application.Features.Hr.Training.Enrollments.Queries.ListEnrollments;
using GreenLand.Application.Features.Hr.Training.Sessions.Commands.CancelSession;
using GreenLand.Application.Features.Hr.Training.Sessions.Commands.CompleteSession;
using GreenLand.Application.Features.Hr.Training.Sessions.Commands.CreateSession;
using GreenLand.Application.Features.Hr.Training.Sessions.Queries.GetSessionById;
using GreenLand.Application.Features.Hr.Training.Sessions.Queries.ListSessions;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/training-sessions")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class TrainingSessionsController(ISender sender) : ControllerBase
{
    public sealed record EnrollRequest(Guid EmployeeId);

    public sealed record CompleteEnrollmentRequest(DateOnly CompletionDate, decimal? Score, string? CertificateReference);

    public sealed record FailEnrollmentRequest(DateOnly CompletionDate, decimal? Score, string? Notes);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? courseId, [FromQuery] TrainingSessionStatus? status, [FromQuery] TrainingDeliveryMode? deliveryMode,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListSessionsQuery(courseId, status, deliveryMode, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetSessionByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateSessionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CompleteSessionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelSessionCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}/enrollments")]
    public async Task<IActionResult> ListEnrollmentsForSession(
        Guid id, [FromQuery] TrainingEnrollmentStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListEnrollmentsQuery(id, null, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/enrollments")]
    public async Task<IActionResult> Enroll(Guid id, [FromBody] EnrollRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EnrollEmployeeCommand(id, request.EmployeeId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("enrollments")]
    public async Task<IActionResult> ListEnrollments(
        [FromQuery] Guid? sessionId, [FromQuery] Guid? employeeId, [FromQuery] TrainingEnrollmentStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListEnrollmentsQuery(sessionId, employeeId, status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("enrollments/{enrollmentId:guid}")]
    public async Task<IActionResult> GetEnrollmentById(Guid enrollmentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetEnrollmentByIdQuery(enrollmentId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("enrollments/{enrollmentId:guid}/complete")]
    public async Task<IActionResult> CompleteEnrollment(Guid enrollmentId, [FromBody] CompleteEnrollmentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new MarkEnrollmentCompletedCommand(enrollmentId, request.CompletionDate, request.Score, request.CertificateReference), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("enrollments/{enrollmentId:guid}/fail")]
    public async Task<IActionResult> FailEnrollment(Guid enrollmentId, [FromBody] FailEnrollmentRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new MarkEnrollmentFailedCommand(enrollmentId, request.CompletionDate, request.Score, request.Notes), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("enrollments/{enrollmentId:guid}/no-show")]
    public async Task<IActionResult> MarkEnrollmentNoShow(Guid enrollmentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkEnrollmentNoShowCommand(enrollmentId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("enrollments/{enrollmentId:guid}/cancel")]
    public async Task<IActionResult> CancelEnrollment(Guid enrollmentId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelEnrollmentCommand(enrollmentId), cancellationToken);
        return result.ToActionResult(this);
    }
}
