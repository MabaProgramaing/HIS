using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Roles.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.Roles.Commands.DeleteRole;

public sealed class DeleteRoleCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IAuditService auditService)
    : IRequestHandler<DeleteRoleCommand, Result>
{
    private const string ProtectedRoleName = "Administrator";

    public async Task<Result> Handle(DeleteRoleCommand request, CancellationToken cancellationToken)
    {
        var roleRepository = unitOfWork.Repository<Role>();

        var role = await roleRepository.FirstOrDefaultAsync(new RoleByIdSpec(request.Id, tracked: true), cancellationToken);

        if (role is null)
            return Result.Failure(Error.NotFound("Role.NotFound", $"Role '{request.Id}' was not found."));

        if (role.Name == ProtectedRoleName)
            return Result.Failure(Error.Forbidden("Role.Protected", $"The '{ProtectedRoleName}' role cannot be deleted."));

        var isAssigned = await dbContext.AppUsers
            .AsNoTracking()
            .AnyAsync(u => u.Roles.Any(r => r.Id == role.Id), cancellationToken);

        if (isAssigned)
            return Result.Failure(Error.Conflict("Role.InUse", "This role is still assigned to one or more users. Remove it from every user first."));

        await roleRepository.SoftDeleteAsync(role.Id, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.RoleDeleted, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username,
            metadata: $"{{\"roleId\":\"{role.Id}\",\"roleName\":\"{role.Name}\"}}", cancellationToken: cancellationToken);

        return Result.Success();
    }
}
