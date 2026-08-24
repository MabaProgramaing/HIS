using FluentValidation;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.CreateCompensationChangeRequest;

public sealed class CreateCompensationChangeRequestCommandValidator : AbstractValidator<CreateCompensationChangeRequestCommand>
{
    public CreateCompensationChangeRequestCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.ChangeType).IsInEnum();
        RuleFor(x => x.ProposedSalary).GreaterThan(0);
        RuleFor(x => x.PerformanceScore).InclusiveBetween(0, 100).When(x => x.PerformanceScore is not null);
        RuleFor(x => x.Justification).MaximumLength(2000);
    }
}
