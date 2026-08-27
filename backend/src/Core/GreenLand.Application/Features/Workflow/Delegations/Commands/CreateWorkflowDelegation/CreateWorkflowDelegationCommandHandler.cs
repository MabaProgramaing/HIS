using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Delegations.Commands.CreateWorkflowDelegation;

public sealed class CreateWorkflowDelegationCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser)
    : IRequestHandler<CreateWorkflowDelegationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWorkflowDelegationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure<Guid>(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        if (request.DelegateId == currentUser.UserId)
            return Result.Failure<Guid>(Error.Validation(
                "WorkflowDelegation.SelfDelegation", "You cannot delegate to yourself."));

        var delegateActive = await dbContext.AppUsers.AsNoTracking()
            .AnyAsync(u => u.Id == request.DelegateId && u.IsActive, cancellationToken);
        if (!delegateActive)
            return Result.Failure<Guid>(Error.Conflict(
                "WorkflowDelegation.DelegateInactive", "The delegate is not an active user."));

        // Window overlap evaluated in memory: SQLite (used by the test fixture) cannot translate
        // DateTimeOffset comparisons; the delegator filters keep both queries bounded.
        var relatedDelegations = await dbContext.PlatformWorkflowDelegations.AsNoTracking()
            .Where(d => !d.IsRevoked
                        && (d.DelegatorId == request.DelegateId && d.DelegateId == currentUser.UserId
                            || d.DelegatorId == currentUser.UserId))
            .ToListAsync(cancellationToken);

        bool Overlaps(WorkflowDelegation d) => d.StartsAt < request.EndsAt && request.StartsAt < d.EndsAt;

        // Loop guard (SWF-DEL-005): refuse if the delegate already has an overlapping delegation
        // back to the current user.
        if (relatedDelegations.Any(d => d.DelegatorId == request.DelegateId && Overlaps(d)))
            return Result.Failure<Guid>(Error.Conflict(
                "WorkflowDelegation.Loop", "The delegate already delegates to you over an overlapping period."));

        if (relatedDelegations.Any(d => d.DelegatorId == currentUser.UserId && Overlaps(d)
                                        && (d.SourceModule == null || request.SourceModule == null
                                            || d.SourceModule == request.SourceModule.Trim().ToLowerInvariant())))
            return Result.Failure<Guid>(Error.Conflict(
                "WorkflowDelegation.Overlap", "You already have an active delegation covering that period and scope."));

        var delegation = WorkflowDelegation.Create(
            currentUser.UserId.Value, request.DelegateId,
            request.StartsAt, request.EndsAt, request.SourceModule, request.Reason);
        await unitOfWork.Repository<WorkflowDelegation>().AddAsync(delegation, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(delegation.Id);
    }
}
