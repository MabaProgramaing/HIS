using FluentValidation;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.ReviseCompensationChangeRequest;

public sealed class ReviseCompensationChangeRequestCommandValidator : AbstractValidator<ReviseCompensationChangeRequestCommand>
{
    public ReviseCompensationChangeRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ProposedSalary).GreaterThan(0);
        RuleFor(x => x.Justification).MaximumLength(2000);
        RuleFor(x => x.PerformanceScore).InclusiveBetween(0, 100).When(x => x.PerformanceScore is not null);
    }
}
