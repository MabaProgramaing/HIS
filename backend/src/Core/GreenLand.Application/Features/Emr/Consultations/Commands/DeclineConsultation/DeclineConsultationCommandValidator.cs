using FluentValidation;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.DeclineConsultation;

public sealed class DeclineConsultationCommandValidator : AbstractValidator<DeclineConsultationCommand>
{
    public DeclineConsultationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
