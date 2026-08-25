using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.ApproveDisciplinaryActionByHr;

public sealed class ApproveDisciplinaryActionByHrCommandValidator : AbstractValidator<ApproveDisciplinaryActionByHrCommand>
{
    public ApproveDisciplinaryActionByHrCommandValidator()
    {
        RuleFor(x => x.ActionId).NotEmpty();
        RuleFor(x => x.ApprovedBy).NotEmpty().MaximumLength(200);
    }
}
