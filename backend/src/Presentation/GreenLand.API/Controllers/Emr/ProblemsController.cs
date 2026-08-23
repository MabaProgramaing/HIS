using GreenLand.API.Extensions;
using GreenLand.Application.Features.Emr.Problems.Commands.AddProblem;
using GreenLand.Application.Features.Emr.Problems.Commands.UpdateProblemStatus;
using GreenLand.Application.Features.Emr.Problems.Queries.ListProblemsForPatient;
using GreenLand.Domain.Entities.Emr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Emr;

[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/emr/problems")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ProblemsController(ISender sender) : ControllerBase
{
    [HttpGet("patient/{patientId:guid}")]
    public async Task<IActionResult> ListForPatient(
        Guid patientId, [FromQuery] ProblemStatus? status, [FromQuery] ProblemChronicity? chronicity, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListProblemsForPatientQuery(patientId, status, chronicity), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Add(AddProblemCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateProblemStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpdateProblemStatusCommand(id, request.Status, request.ResolvedDate), cancellationToken);
        return result.ToActionResult(this);
    }
}

public sealed record UpdateProblemStatusRequest(ProblemStatus Status, DateOnly? ResolvedDate);
