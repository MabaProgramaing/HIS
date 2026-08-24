using FluentValidation;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.CreateSalaryBand;

public sealed class CreateSalaryBandCommandValidator : AbstractValidator<CreateSalaryBandCommand>
{
    public CreateSalaryBandCommandValidator()
    {
        RuleFor(x => x.JobGradeId).NotEmpty();
        RuleFor(x => x.MinSalary).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxSalary).GreaterThanOrEqualTo(x => x.MinSalary);
        RuleFor(x => x.MidSalary).InclusiveBetween(0, decimal.MaxValue)
            .Must((command, mid) => mid >= command.MinSalary && mid <= command.MaxSalary)
            .WithMessage("Midpoint salary must be between the minimum and maximum.");
    }
}
