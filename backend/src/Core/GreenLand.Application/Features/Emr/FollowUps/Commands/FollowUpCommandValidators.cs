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
        RuleForEach(x => x.RequiredOutcomeInstruments).NotEmpty().MaximumLength(32);
    }
}

public sealed class SetFollowUpOutcomeMeasuresCommandValidator : AbstractValidator<SetFollowUpOutcomeMeasuresCommand>
{
    public SetFollowUpOutcomeMeasuresCommandValidator()
    {
        RuleFor(x => x.FollowUpId).NotEmpty();
        RuleFor(x => x.InstrumentCodes).NotNull();
        RuleForEach(x => x.InstrumentCodes).NotEmpty().MaximumLength(32);
    }
}

public sealed class LinkFollowUpAppointmentCommandValidator : AbstractValidator<LinkFollowUpAppointmentCommand>
{
    public LinkFollowUpAppointmentCommandValidator()
    {
        RuleFor(x => x.FollowUpId).NotEmpty();
        RuleFor(x => x.AppointmentId).NotEmpty();
    }
}
