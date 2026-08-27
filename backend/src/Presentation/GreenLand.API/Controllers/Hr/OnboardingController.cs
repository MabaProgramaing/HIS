using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Onboarding.Commands.CancelOnboarding;
using GreenLand.Application.Features.Hr.Onboarding.Commands.CompleteOnboardingTask;
using GreenLand.Application.Features.Hr.Onboarding.Commands.SkipOnboardingTask;
using GreenLand.Application.Features.Hr.Onboarding.Commands.StartOnboarding;
using GreenLand.Application.Features.Hr.Onboarding.Queries.GetOnboardingInstanceById;
using GreenLand.Application.Features.Hr.Onboarding.Queries.ListOnboardingInstances;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/onboarding")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class OnboardingController(ISender sender) : ControllerBase
{
    public sealed record StartRequest(Guid EmployeeId, Guid? TemplateId);

    public sealed record CompleteTaskRequest(
        string? EvidenceNote,
        bool ProvisionUserAccount = false,
        string? UserAccountUsername = null,
        string? UserAccountPassword = null);

    public sealed record SkipTaskRequest(string? Reason);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId,
        [FromQuery] OnboardingInstanceStatus? status,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListOnboardingInstancesQuery(employeeId, status, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetOnboardingInstanceByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("start")]
    [Idempotent]
    public async Task<IActionResult> Start([FromBody] StartRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartOnboardingCommand(request.EmployeeId, request.TemplateId), cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new CancelOnboardingCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("tasks/{taskId:guid}/complete")]
    public async Task<IActionResult> CompleteTask(Guid taskId, [FromBody] CompleteTaskRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CompleteOnboardingTaskCommand(
                taskId, request.EvidenceNote, request.ProvisionUserAccount, request.UserAccountUsername, request.UserAccountPassword),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("tasks/{taskId:guid}/skip")]
    public async Task<IActionResult> SkipTask(Guid taskId, [FromBody] SkipTaskRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SkipOnboardingTaskCommand(taskId, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}
