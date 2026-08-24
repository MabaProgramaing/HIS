using FluentValidation;

namespace GreenLand.Application.Features.Hr.Jobs.Commands.CreateJob;

public sealed class CreateJobCommandValidator : AbstractValidator<CreateJobCommand>
{
    public CreateJobCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
        RuleFor(x => x.JobFamilyId).NotEmpty();
        RuleFor(x => x.ArabicName).MaximumLength(300);
        RuleFor(x => x.JobFunction).MaximumLength(200);
        RuleFor(x => x.JobCategory).MaximumLength(200);
        RuleFor(x => x.JobLevel).MaximumLength(200);
        RuleFor(x => x.CareerLevel).MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(4000);
        RuleFor(x => x.Responsibilities).MaximumLength(4000);
        RuleFor(x => x.RequiredQualifications).MaximumLength(4000);
        RuleFor(x => x.RequiredEducation).MaximumLength(1000);
        RuleFor(x => x.MinimumExperienceYears).GreaterThanOrEqualTo(0);
        RuleFor(x => x.RequiredSkills).MaximumLength(4000);
        RuleFor(x => x.WorkingConditions).MaximumLength(2000);
        RuleFor(x => x.PhysicalRequirements).MaximumLength(2000);
        RuleFor(x => x.RiskClassification).IsInEnum();
    }
}
