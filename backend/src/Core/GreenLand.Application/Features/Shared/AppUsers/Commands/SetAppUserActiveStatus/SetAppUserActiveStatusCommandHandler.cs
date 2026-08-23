using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.SetAppUserActiveStatus;

public sealed class SetAppUserActiveStatusCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<SetAppUserActiveStatusCommand, Result>
{
    public async Task<Result> Handle(SetAppUserActiveStatusCommand request, CancellationToken cancellationToken)
    {
        if (!request.IsActive && request.Id == currentUser.UserId)
            return Result.Failure(Error.Validation("AppUser.CannotDeactivateSelf", "You cannot deactivate your own account."));

        var repository = unitOfWork.Repository<AppUser>();

        var user = await repository.FirstOrDefaultAsync(new AppUserByIdSpec(request.Id, tracked: true), cancellationToken);

        if (user is null)
            return Result.Failure(Error.NotFound("AppUser.NotFound", $"App user '{request.Id}' was not found."));

        if (request.IsActive)
            user.Activate();
        else
            user.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            request.IsActive ? AuditEventTypes.AppUserActivated : AuditEventTypes.AppUserDeactivated, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username, subjectUserId: user.Id,
            cancellationToken: cancellationToken);

        return Result.Success();
    }
}
