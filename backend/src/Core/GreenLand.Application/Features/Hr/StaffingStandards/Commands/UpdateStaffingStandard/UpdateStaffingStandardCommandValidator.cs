using FluentValidation;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Commands.UpdateStaffingStandard;

public sealed class UpdateStaffingStandardCommandValidator : AbstractValidator<UpdateStaffingStandardCommand>
{
    public UpdateStaffingStandardCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.MetricType).IsInEnum();
        RuleFor(x => x.WorkloadUnitsPerStaff).GreaterThan(0);
        RuleFor(x => x.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo is not null)
            .WithMessage("Effective-to date cannot be before effective-from date.");
    }
}
