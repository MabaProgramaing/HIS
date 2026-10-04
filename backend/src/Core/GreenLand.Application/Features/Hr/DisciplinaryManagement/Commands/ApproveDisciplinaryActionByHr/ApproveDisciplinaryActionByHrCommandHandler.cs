using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ApproveDisciplinaryActionByHr;

public sealed class ApproveDisciplinaryActionByHrCommandHandler(
    IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider, ICurrentUserService currentUser)
    : IRequestHandler<ApproveDisciplinaryActionByHrCommand, Result>
{
    public async Task<Result> Handle(ApproveDisciplinaryActionByHrCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<DisciplinaryAction>();
        var action = await repository.GetByIdAsync(request.ActionId, cancellationToken);

        if (action is null)
            return Result.Failure(Error.NotFound("DisciplinaryAction.NotFound", $"Disciplinary action '{request.ActionId}' was not found."));

        if (action.Status != DisciplinaryActionStatus.Proposed)
            return Result.Failure(Error.Conflict("DisciplinaryAction.NotProposed", "Only a proposed action can receive HR approval."));

        // The approver is read from the authenticated principal at the point of use -- the request has no
        // say in it and no field to say it with. An unauthenticated caller cannot get this far through the
        // pipeline, so this is a guard against a mis-wired direct call, not an expected path.
        if (currentUser.UserId is not { } approverUserId)
        {
            return Result.Failure(Error.Unauthorized(
                "DisciplinaryAction.ApproverUnknown",
                "HR approval must be recorded against an authenticated user."));
        }

        action.ApproveByHr(approverUserId, dateTimeProvider.UtcNow);
        repository.Update(action);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
