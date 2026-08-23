using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.AppUsers.Specifications;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using MediatR;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.UpdateAppUser;

public sealed class UpdateAppUserCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IAuditService auditService)
    : IRequestHandler<UpdateAppUserCommand, Result>
{
    public async Task<Result> Handle(UpdateAppUserCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<AppUser>();

        var user = await repository.FirstOrDefaultAsync(new AppUserByIdSpec(request.Id, tracked: true), cancellationToken);

        if (user is null)
            return Result.Failure(Error.NotFound("AppUser.NotFound", $"App user '{request.Id}' was not found."));

        user.UpdateProfile(
            PersonName.Create(request.FirstName, request.LastName),
            ContactInfo.Create(request.Email, request.PhoneNumber));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            AuditEventTypes.AppUserUpdated, AuditResults.Success,
            actorUserId: currentUser.UserId, actorUsername: currentUser.Username, subjectUserId: user.Id,
            cancellationToken: cancellationToken);

        return Result.Success();
    }
}
