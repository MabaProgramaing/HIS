using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Patients;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/patient-merges")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class PatientMergesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool openOnly, CancellationToken cancellationToken)
        => (await sender.Send(new ListPatientMergeRequestsQuery(openOnly), cancellationToken)).ToActionResult(this);

    [HttpPost]
    // Named Submit, not Request: an action called Request hides ControllerBase.Request, so
    // HttpContext's request object becomes unreachable by name anywhere in this controller.
    public async Task<IActionResult> Submit(RequestPatientMergeCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);

        return result.IsSuccess
            ? Created(string.Empty, new { id = result.Value })
            : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/review")]
    public async Task<IActionResult> Review(Guid id, [FromBody] ReviewMergeRequest request, CancellationToken cancellationToken)
        => (await sender.Send(new ReviewPatientMergeCommand(id, request.Approve, request.Notes), cancellationToken))
            .ToActionResult(this);

    [HttpPut("{id:guid}/withdraw")]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new WithdrawPatientMergeCommand(id), cancellationToken)).ToActionResult(this);

    [HttpPost("{id:guid}/execute")]
    public async Task<IActionResult> Execute(Guid id, CancellationToken cancellationToken)
        => (await sender.Send(new ExecutePatientMergeCommand(id), cancellationToken)).ToActionResult(this);
}

public sealed record ReviewMergeRequest(bool Approve, string? Notes);
