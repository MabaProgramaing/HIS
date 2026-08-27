using GreenLand.API.Extensions;
using GreenLand.Application.Features.Shared.AuditLog.Queries.GetAuditLog;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Shared;

/// <summary>
/// Cross-entity "who did what when" activity log, distinct from AuditEventsController: that one
/// exposes hand-recorded security/auth events (login, MFA, session, break-glass access); this one
/// exposes AuditLog rows written automatically by AuditLoggingBehavior for commands marked
/// IAuditableAction. Gated by audit:log:read, which is Administrator-only by default -- see
/// IdentitySeeder, where the Administrator role auto-receives every seeded permission, so granting
/// this permission to any other role is an explicit, separate decision.
/// </summary>
[Authorize]
[ApiController]
[Route("api/v{version:apiVersion}/audit-log")]
[Asp.Versioning.ApiVersion(1.0)]
[Produces("application/json")]
public sealed class AuditLogController(ISender sender) : ControllerBase
{
    /// <summary>Lists activity log entries, optionally filtered by date range, user, entity, or action, using cursor pagination.</summary>
    /// <param name="fromDate">Optional inclusive lower bound on when the action occurred.</param>
    /// <param name="toDate">Optional inclusive upper bound on when the action occurred.</param>
    /// <param name="userId">Optional filter to a single acting user.</param>
    /// <param name="entityName">Optional filter to a single entity type, e.g. "Warehouse".</param>
    /// <param name="action">Optional filter to a single command type name, e.g. "CreateWarehouseCommand".</param>
    /// <param name="afterId">The <c>id</c> of the last entry from a previous page, to continue from.</param>
    /// <param name="pageSize">Number of entries to return (default 20).</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromQuery] DateTimeOffset? fromDate,
        [FromQuery] DateTimeOffset? toDate,
        [FromQuery] Guid? userId,
        [FromQuery] string? entityName,
        [FromQuery] string? action,
        [FromQuery] Guid? afterId,
        [FromQuery] int pageSize,
        CancellationToken cancellationToken)
    {
        var query = new GetAuditLogQuery(fromDate, toDate, userId, entityName, action, afterId, pageSize == 0 ? 20 : pageSize);
        var result = await sender.Send(query, cancellationToken);
        return result.ToActionResult(this);
    }
}
