using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.RemoveRoleFromUser;

public sealed class RemoveRoleFromUserCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<RemoveRoleFromUserCommand, Result>
{
    public async Task<Result> Handle(RemoveRoleFromUserCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Repository<AppUser>().FirstOrDefaultAsync(
            new AppUserByIdSpec(request.AppUserId, includeRoles: true, tracked: true), cancellationToken);

        if (user is null)
            return Result.Failure(Error.NotFound("AppUser.NotFound", $"App user '{request.AppUserId}' was not found."));

        user.RemoveRole(request.RoleId);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.RoleRemoved, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username, subjectUserId: user.Id,
            metadata: $"{{\"roleId\":\"{request.RoleId}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
