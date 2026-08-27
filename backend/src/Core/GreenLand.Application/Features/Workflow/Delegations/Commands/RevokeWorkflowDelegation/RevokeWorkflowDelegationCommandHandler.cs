using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Workflow.Delegations.Commands.RevokeWorkflowDelegation;

public sealed class RevokeWorkflowDelegationCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RevokeWorkflowDelegationCommand, Result>
{
    public async Task<Result> Handle(RevokeWorkflowDelegationCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null)
            return Result.Failure(Error.Unauthorized("Auth.Unauthenticated", "The current user could not be identified."));

        var delegation = await dbContext.PlatformWorkflowDelegations
            .FirstOrDefaultAsync(d => d.Id == request.DelegationId, cancellationToken);
        if (delegation is null)
            return Result.Failure(Error.NotFound(
                "WorkflowDelegation.NotFound", $"Delegation '{request.DelegationId}' was not found."));

        if (delegation.DelegatorId != currentUser.UserId)
            return Result.Failure(Error.Forbidden(
                "WorkflowDelegation.NotOwner", "Only the delegator can revoke this delegation."));

        if (delegation.IsRevoked)
            return Result.Failure(Error.Conflict(
                "WorkflowDelegation.AlreadyRevoked", "This delegation has already been revoked."));

        delegation.Revoke(dateTimeProvider.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
