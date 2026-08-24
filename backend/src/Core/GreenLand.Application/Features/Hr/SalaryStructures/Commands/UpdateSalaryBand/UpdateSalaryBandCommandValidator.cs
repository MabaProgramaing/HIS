using FluentValidation;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.UpdateSalaryBand;

public sealed class UpdateSalaryBandCommandValidator : AbstractValidator<UpdateSalaryBandCommand>
{
    public UpdateSalaryBandCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.MinSalary).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxSalary).GreaterThanOrEqualTo(x => x.MinSalary);
        RuleFor(x => x.MidSalary)
            .Must((command, mid) => mid >= command.MinSalary && mid <= command.MaxSalary)
            .WithMessage("Midpoint salary must be between the minimum and maximum.");
    }
}
