using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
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

        var user = AppUser.Create(
            request.Username,
            passwordHasher.Hash(request.Password),
            PersonName.Create(request.FirstName, request.LastName),
            ContactInfo.Create(request.Email, request.PhoneNumber),
            request.ModuleAccess);

        await repository.AddAsync(user, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(user.Id);
    }
}
