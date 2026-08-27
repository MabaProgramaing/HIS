using FluentValidation;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Commands.CreateStaffingStandard;

public sealed class CreateStaffingStandardCommandValidator : AbstractValidator<CreateStaffingStandardCommand>
{
    public CreateStaffingStandardCommandValidator()
    {
        RuleFor(x => x.OrgUnitId).NotEmpty();
        RuleFor(x => x.JobId).NotEmpty();
        RuleFor(x => x.MetricType).IsInEnum();
        RuleFor(x => x.WorkloadUnitsPerStaff).GreaterThan(0);
        RuleFor(x => x.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo is not null)
            .WithMessage("Effective-to date cannot be before effective-from date.");
    }
}
