using FluentValidation;

namespace GreenLand.Application.Features.Shared.AppUsers.Commands.AssignRoleToUser;

public sealed class AssignRoleToUserCommandValidator : AbstractValidator<AssignRoleToUserCommand>
{
    public AssignRoleToUserCommandValidator()
    {
        RuleFor(x => x.AppUserId).NotEmpty();
        RuleFor(x => x.RoleName).NotEmpty().MaximumLength(128);
    }
}
