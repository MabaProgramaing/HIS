using FluentValidation;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.RemoveRoleFromUser;

public sealed class RemoveRoleFromUserCommandValidator : AbstractValidator<RemoveRoleFromUserCommand>
{
    public RemoveRoleFromUserCommandValidator()
    {
        RuleFor(x => x.AppUserId).NotEmpty();
        RuleFor(x => x.RoleId).NotEmpty();
    }
}
