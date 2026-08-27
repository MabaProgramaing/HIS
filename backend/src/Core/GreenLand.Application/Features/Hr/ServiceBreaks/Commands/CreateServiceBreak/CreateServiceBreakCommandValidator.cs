using FluentValidation;

namespace GreenLand.Application.Features.Hr.ServiceBreaks.Commands.CreateServiceBreak;

public sealed class CreateServiceBreakCommandValidator : AbstractValidator<CreateServiceBreakCommand>
{
    public CreateServiceBreakCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.BreakEnd).GreaterThanOrEqualTo(x => x.BreakStart)
            .When(x => x.BreakEnd is not null)
            .WithMessage("Break end date cannot be before the break start date.");
    }
}
