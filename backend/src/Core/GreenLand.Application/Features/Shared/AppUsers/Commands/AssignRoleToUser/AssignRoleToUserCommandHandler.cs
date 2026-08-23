using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Application.Features.Shared.Roles.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.AssignRoleToUser;

public sealed class AssignRoleToUserCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<AssignRoleToUserCommand, Result>
{
    public async Task<Result> Handle(AssignRoleToUserCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Repository<AppUser>().FirstOrDefaultAsync(
            new AppUserByIdSpec(request.AppUserId, includeRoles: true, tracked: true), cancellationToken);

        if (user is null)
            return Result.Failure(Error.NotFound("AppUser.NotFound", $"App user '{request.AppUserId}' was not found."));

        var role = await unitOfWork.Repository<Role>().FirstOrDefaultAsync(
            new RoleByNameSpec(request.RoleName, tracked: true), cancellationToken);

        if (role is null)
            return Result.Failure(Error.NotFound("Role.NotFound", $"Role '{request.RoleName}' was not found."));

        user.AssignRole(role);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.RoleAssigned, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username, subjectUserId: user.Id,
            metadata: $"{{\"roleName\":\"{role.Name}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
