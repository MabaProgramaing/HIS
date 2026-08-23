using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Roles.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Roles.Commands.UpdateRole;

public sealed class UpdateRoleCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<UpdateRoleCommand, Result>
{
    private const string ProtectedRoleName = "Administrator";

    public async Task<Result> Handle(UpdateRoleCommand request, CancellationToken cancellationToken)
    {
        var roleRepository = unitOfWork.Repository<Role>();

        var role = await roleRepository.FirstOrDefaultAsync(
            new RoleByIdSpec(request.Id, includePermissions: true, tracked: true), cancellationToken);

        if (role is null)
            return Result.Failure(Error.NotFound("Role.NotFound", $"Role '{request.Id}' was not found."));

        if (role.Name == ProtectedRoleName)
            return Result.Failure(Error.Forbidden("Role.Protected", $"The '{ProtectedRoleName}' role cannot be edited."));

        var duplicate = await roleRepository.FirstOrDefaultAsync(new RoleByNameSpec(request.Name), cancellationToken);

        if (duplicate is not null && duplicate.Id != role.Id)
            return Result.Failure(Error.Conflict("Role.NameTaken", $"Role '{request.Name}' already exists."));

        var permissionCodes = request.PermissionCodes.Distinct().ToList();

        var permissions = await unitOfWork.Repository<Permission>()
            .ListAsync(new PermissionsByCodesSpec(permissionCodes, tracked: true), cancellationToken);

        if (permissions.Count != permissionCodes.Count)
        {
            var missing = permissionCodes.Except(permissions.Select(p => p.Code));
            return Result.Failure(Error.NotFound("Permission.NotFound", $"Unknown permission code(s): {string.Join(", ", missing)}."));
        }

        role.Update(request.Name, request.Description);
        role.ReplacePermissions(permissions);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.RoleUpdated, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
            metadata: $"{{\"roleId\":\"{role.Id}\",\"roleName\":\"{role.Name}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
