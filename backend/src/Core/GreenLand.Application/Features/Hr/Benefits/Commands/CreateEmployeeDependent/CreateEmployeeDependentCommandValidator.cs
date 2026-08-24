using FluentValidation;

namespace GreenLand.Application.Features.Hr.Benefits.Commands.CreateEmployeeDependent;

public sealed class CreateEmployeeDependentCommandValidator : AbstractValidator<CreateEmployeeDependentCommand>
{
    public CreateEmployeeDependentCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Relationship).IsInEnum();
    }
}
