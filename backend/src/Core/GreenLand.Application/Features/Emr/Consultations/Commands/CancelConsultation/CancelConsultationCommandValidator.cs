using FluentValidation;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.CancelConsultation;

public sealed class CancelConsultationCommandValidator : AbstractValidator<CancelConsultationCommand>
{
    public CancelConsultationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(2000);
    }
}
