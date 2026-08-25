using FluentValidation;

namespace GreenLand.Application.Features.Hr.DisciplinaryManagement.Commands.CreateDisciplinaryCase;

public sealed class CreateDisciplinaryCaseCommandValidator : AbstractValidator<CreateDisciplinaryCaseCommand>
{
    public CreateDisciplinaryCaseCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.ReportedBy).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
    }
}
