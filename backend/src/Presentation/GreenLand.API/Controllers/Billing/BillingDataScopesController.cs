using GreenLand.API.Extensions;
using GreenLand.Application.Features.Billing.DataScopes.Commands.SetBillingDataScope;
using GreenLand.Application.Features.Billing.DataScopes.Queries.ListBillingDataScopes;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Billing;

/// <summary>
/// Restricts a user's own billing document lists to a branch and/or company (spec §60 Data Scope
/// Permissions -- "User can view invoices BUT only for Hebron Branch"). A user with no assignment here is
/// unrestricted; a caller holding <c>billing:data-scope:cross-branch:read</c>/<c>cross-company:read</c> is
/// never restricted regardless of their own assignment.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/billing/data-scopes")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class BillingDataScopesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        (await sender.Send(new ListBillingDataScopesQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Sets, or with both null clears, a user's branch/company restriction.</summary>
    [HttpPut("{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(ProblemDetails))]
    [ProducesResponseType(StatusCodes.Status404NotFound, Type = typeof(ProblemDetails))]
    public async Task<IActionResult> Set(Guid userId, [FromBody] SetBillingDataScopeRequest request, CancellationToken cancellationToken) =>
        (await sender.Send(new SetBillingDataScopeCommand(userId, request.BranchId, request.CompanyId), cancellationToken)).ToActionResult(this);

    public sealed record SetBillingDataScopeRequest(Guid? BranchId, Guid? CompanyId);
}
