using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.Roles.Specifications;
using GreenLand.Domain.Entities.Shared;
using MediatR;

namespace GreenLand.Application.Features.Shared.Roles.Commands.CreateRole;

public sealed class CreateRoleCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateRoleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateRoleCommand request, CancellationToken cancellationToken)
    {
        var roleRepository = unitOfWork.Repository<Role>();

        var existing = await roleRepository.FirstOrDefaultAsync(new RoleByNameSpec(request.Name), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("Role.NameTaken", $"Role '{request.Name}' already exists."));

        var permissionCodes = request.PermissionCodes.Distinct().ToList();

        var permissions = await unitOfWork.Repository<Permission>()
            .ListAsync(new PermissionsByCodesSpec(permissionCodes, tracked: true), cancellationToken);

        if (permissions.Count != permissionCodes.Count)
        {
            var missing = permissionCodes.Except(permissions.Select(p => p.Code));
            return Result.Failure<Guid>(Error.NotFound("Permission.NotFound", $"Unknown permission code(s): {string.Join(", ", missing)}."));
        }

        var role = Role.Create(request.Name, request.Description);

        foreach (var permission in permissions)
            role.AddPermission(permission);

        await roleRepository.AddAsync(role, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(role.Id);
    }
}
