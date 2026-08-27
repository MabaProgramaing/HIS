using FluentValidation;

namespace GreenLand.Application.Features.Emr.FollowUps.Commands;

public sealed class CreateFollowUpCommandValidator : AbstractValidator<CreateFollowUpCommand>
{
    public CreateFollowUpCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Specialty).NotEmpty().When(x => x.SpecialtyItemId is null)
            .WithMessage("Either a specialty reference or a specialty is required.");
        RuleFor(x => x.Specialty).MaximumLength(200);
        RuleFor(x => x.Reason).MaximumLength(1000);
        RuleFor(x => x.Instructions).MaximumLength(2000);
    }
}

public sealed class ScheduleFollowUpCommandValidator : AbstractValidator<ScheduleFollowUpCommand>
{
    public ScheduleFollowUpCommandValidator()
    {
        RuleFor(x => x.FollowUpId).NotEmpty();
        RuleFor(x => x.AppointmentReference).NotEmpty().MaximumLength(200);
    }
}
