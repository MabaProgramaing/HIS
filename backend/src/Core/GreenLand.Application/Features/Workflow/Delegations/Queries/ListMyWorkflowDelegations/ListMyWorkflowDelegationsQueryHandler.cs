using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Delegations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Delegations.Queries.ListMyWorkflowDelegations;

public sealed class ListMyWorkflowDelegationsQueryHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ListMyWorkflowDelegationsQuery, Result<IReadOnlyList<WorkflowDelegationDto>>>
{
    public async Task<Result<IReadOnlyList<WorkflowDelegationDto>>> Handle(
        ListMyWorkflowDelegationsQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<IReadOnlyList<WorkflowDelegationDto>>(
                Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var delegations = await dbContext.PlatformWorkflowDelegations.AsNoTracking()
            .Where(d => d.DelegatorId == currentUser.UserId || d.DelegateId == currentUser.UserId)
            .ToListAsync(cancellationToken);

        var userIds = delegations.SelectMany(d => new[] { d.DelegatorId, d.DelegateId }).Distinct().ToList();
        var usernames = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Username })
            .ToDictionaryAsync(u => u.Id, u => u.Username, cancellationToken);

        var now = dateTimeProvider.UtcNow;
        var dtos = delegations
            .OrderByDescending(d => d.StartsAt)
            .Select(d => new WorkflowDelegationDto(
                d.Id,
                d.DelegatorId, usernames.GetValueOrDefault(d.DelegatorId, "?"),
                d.DelegateId, usernames.GetValueOrDefault(d.DelegateId, "?"),
                d.StartsAt, d.EndsAt, d.SourceModule, d.Reason,
                d.IsRevoked ? "Revoked"
                    : d.EndsAt <= now ? "Expired"
                    : d.StartsAt > now ? "Scheduled"
                    : "Active"))
            .ToList();

        return Result.Success<IReadOnlyList<WorkflowDelegationDto>>(dtos);
    }
}
