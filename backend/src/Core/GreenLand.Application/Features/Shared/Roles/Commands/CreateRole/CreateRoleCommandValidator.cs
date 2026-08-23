using FluentValidation;

namespace GreenLand.Application.Features.Shared.Roles.Commands.CreateRole;

public sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(512);
        RuleFor(x => x.PermissionCodes).NotEmpty();
        RuleForEach(x => x.PermissionCodes).NotEmpty();
    }
}
