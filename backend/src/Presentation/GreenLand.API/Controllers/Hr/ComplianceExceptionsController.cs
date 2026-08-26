using GreenLand.API.Extensions;
using GreenLand.Application.Features.Hr.ComplianceExceptions.Commands.CreateComplianceException;
using GreenLand.Application.Features.Hr.ComplianceExceptions.Commands.RevokeComplianceException;
using GreenLand.Application.Features.Hr.ComplianceExceptions.Queries.ListComplianceExceptions;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Hr;

/// <summary>Compliance Exceptions (spec §209) -- lean CRUD (Create/Revoke/List, no Update) for a documented,
/// time-boxed waiver of a compliance requirement. See <see cref="Domain.Entities.Hr.ComplianceException"/>'s
/// own doc comment for why there is no Update endpoint.</summary>
[ApiController]
[Authorize]
[Route("api/v{version:apiVersion}/hr/compliance-exceptions")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class ComplianceExceptionsController(ISender sender) : ControllerBase
{
    public sealed record RevokeRequest(string Reason);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] ComplianceExceptionStatus? status,
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new ListComplianceExceptionsQuery(status, pageNumber, pageSize), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateComplianceExceptionCommand command, CancellationToken cancellationToken)
    {
        var result = await sender.Send(command, cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPut("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, [FromBody] RevokeRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RevokeComplianceExceptionCommand(id, request.Reason), cancellationToken);
        return result.ToActionResult(this);
    }
}
