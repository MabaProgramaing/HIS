using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Features.Hr.Credentials.Commands.CompleteCredentialVerification;
using GreenLand.Application.Features.Hr.Credentials.Commands.CreateCredential;
using GreenLand.Application.Features.Hr.Credentials.Commands.MarkCredentialExpired;
using GreenLand.Application.Features.Hr.Credentials.Commands.ReinstateCredential;
using GreenLand.Application.Features.Hr.Credentials.Commands.RenewCredential;
using GreenLand.Application.Features.Hr.Credentials.Commands.RevokeCredential;
using GreenLand.Application.Features.Hr.Credentials.Commands.StartCredentialVerification;
using GreenLand.Application.Features.Hr.Credentials.Commands.SubmitCredentialForVerification;
using GreenLand.Application.Features.Hr.Credentials.Commands.SuspendCredential;
using GreenLand.Application.Features.Hr.Credentials.Commands.UpdateCredential;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetCredentialById;
using GreenLand.Application.Features.Hr.Credentials.Queries.GetExpiringCredentials;
using GreenLand.Application.Features.Hr.Credentials.Queries.ListCredentials;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/credentials")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class CredentialsController(ISender sender) : ControllerBase
{
    public sealed record StartVerificationRequest(string? Method, string? Source);

    public sealed record CompleteVerificationRequest(PsvStatus VerificationResult, string? EvidenceNotes, bool IsPrimarySourceVerified);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] Guid? employeeId,
        [FromQuery] CredentialCategory? category,
        [FromQuery] CredentialVerificationStatus? status,
        [FromQuery] bool currentVersionOnly,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new ListCredentialsQuery(
            employeeId, category, status, currentVersionOnly, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("expiring")]
    public async Task<IActionResult> Expiring(
        [FromQuery] int daysAhead, [FromQuery] int pageNumber, [FromQuery] int pageSize, CancellationToken cancellationToken)
    {
        var query = new GetExpiringCredentialsQuery(daysAhead == 0 ? 90 : daysAhead, pageNumber == 0 ? 1 : pageNumber, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCredentialByIdQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    [Idempotent]
    public async Task<IActionResult> Create(CreateCredentialCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/renew")]
    [Idempotent]
    public async Task<IActionResult> Renew(Guid id, [FromBody] RenewCredentialCommand command, CancellationToken cancellationToken)
    {
        if (id != command.CredentialId)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value, version = "1" }, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateCredentialCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest();

        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("{id:guid}/submit")]
    [Idempotent]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitCredentialForVerificationCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("verifications/{verificationId:guid}/start")]
    public async Task<IActionResult> StartVerification(Guid verificationId, [FromBody] StartVerificationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new StartCredentialVerificationCommand(verificationId, request.Method, request.Source), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("verifications/{verificationId:guid}/complete")]
    public async Task<IActionResult> CompleteVerification(Guid verificationId, [FromBody] CompleteVerificationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CompleteCredentialVerificationCommand(verificationId, request.VerificationResult, request.EvidenceNotes, request.IsPrimarySourceVerified),
            cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SuspendCredentialCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/reinstate")]
    public async Task<IActionResult> Reinstate(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ReinstateCredentialCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RevokeCredentialCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/mark-expired")]
    public async Task<IActionResult> MarkExpired(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkCredentialExpiredCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
