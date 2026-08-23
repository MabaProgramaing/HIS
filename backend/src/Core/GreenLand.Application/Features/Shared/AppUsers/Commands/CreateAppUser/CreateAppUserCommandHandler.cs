using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Application.Features.Shared.Roles.Specifications;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using MediatR;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.CreateAppUser;

public sealed class CreateAppUserCommandHandler(IUnitOfWork unitOfWork, IPasswordHasher passwordHasher)
    : IRequestHandler<CreateAppUserCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateAppUserCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AppUser>();

        var existing = await repository.FirstOrDefaultAsync(new AppUserByUsernameSpec(request.Username), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("AppUser.UsernameTaken", $"Username '{request.Username}' is already taken."));

        var roleNames = (request.RoleNames ?? []).Distinct().ToList();
        var roles = roleNames.Count == 0
            ? []
            : await unitOfWork.Repository<Role>().ListAsync(new RolesByNamesSpec(roleNames, tracked: true), cancellationToken);

        if (roles.Count != roleNames.Count)
        {
            var missing = roleNames.Except(roles.Select(r => r.Name));
            return Result.Failure<Guid>(Error.NotFound("Role.NotFound", $"Unknown role(s): {string.Join(", ", missing)}."));
        }

        var user = AppUser.Create(
            request.Username,
            passwordHasher.Hash(request.Password),
            PersonName.Create(request.FirstName, request.LastName),
            ContactInfo.Create(request.Email, request.PhoneNumber));

        foreach (var role in roles)
            user.AssignRole(role);

        await repository.AddAsync(user, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(user.Id);
    }
}
