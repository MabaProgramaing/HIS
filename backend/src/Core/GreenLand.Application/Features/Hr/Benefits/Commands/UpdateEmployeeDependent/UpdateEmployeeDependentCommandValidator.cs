using FluentValidation;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.UpdateEmployeeDependent;

public sealed class UpdateEmployeeDependentCommandValidator : AbstractValidator<UpdateEmployeeDependentCommand>
{
    public UpdateEmployeeDependentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Relationship).IsInEnum();
    }
}
