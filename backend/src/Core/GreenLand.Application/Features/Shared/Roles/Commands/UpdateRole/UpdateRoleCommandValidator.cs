using FluentValidation;

namespace GreenLand.Application.Features.Shared.Roles.Commands.UpdateRole;

public sealed class UpdateRoleCommandValidator : AbstractValidator<UpdateRoleCommand>
{
    public UpdateRoleCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(512);
        RuleFor(x => x.PermissionCodes).NotEmpty();
        RuleForEach(x => x.PermissionCodes).NotEmpty();
    }
}
