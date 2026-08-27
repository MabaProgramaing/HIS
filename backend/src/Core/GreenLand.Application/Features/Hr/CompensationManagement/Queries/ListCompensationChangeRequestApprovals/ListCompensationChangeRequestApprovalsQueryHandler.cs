using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CompensationManagement.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Queries.ListCompensationChangeRequestApprovals;

/// <summary>
/// Resolves the request's <c>WorkflowInstance</c> (by EntityType/EntityId, since the generic engine
/// replaced this module's own <c>CompensationChangeRequestApproval</c> table) and projects its step
/// instances/decisions into the same <see cref="CompensationChangeRequestApprovalDto"/> shape the existing
/// frontend already consumes, unchanged. A request with no instance yet (still Draft) or one predating
/// this retrofit simply yields an empty list, same as before.
/// </summary>
public sealed class ListCompensationChangeRequestApprovalsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCompensationChangeRequestApprovalsQuery, Result<List<CompensationChangeRequestApprovalDto>>>
{
    public async Task<Result<List<CompensationChangeRequestApprovalDto>>> Handle(ListCompensationChangeRequestApprovalsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from wi in dbContext.WorkflowInstances.AsNoTracking()
            where wi.EntityType == "CompensationChangeRequest" && wi.EntityId == request.CompensationChangeRequestId
            join si in dbContext.WorkflowStepInstances.AsNoTracking() on wi.Id equals si.WorkflowInstanceId
            join sd in dbContext.WorkflowStepDefinitions.AsNoTracking() on si.WorkflowStepDefinitionId equals sd.Id
            join dec in dbContext.WorkflowStepDecisions.AsNoTracking() on si.Id equals dec.WorkflowStepInstanceId
            join e in dbContext.Employees.AsNoTracking() on dec.ApproverEmployeeId equals e.Id
            select new CompensationChangeRequestApprovalDto(
                dec.Id, request.CompensationChangeRequestId, sd.Name, dec.ApproverEmployeeId,
                e.Name.FirstName + " " + e.Name.LastName, dec.Decision.ToString(), dec.Comments, dec.DecidedAt))
            .ToListAsync(cancellationToken);

        // Ordered client-side rather than via an ORDER BY on a DateTimeOffset column -- keeps this
        // portable (SQLite, used by this codebase's own test suite, can't translate that ORDER BY).
        return Result.Success(items.OrderBy(a => a.DecidedAt).ToList());
    }
}
