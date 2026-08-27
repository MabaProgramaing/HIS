using FluentValidation;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.AcceptConsultation;

public sealed class AcceptConsultationCommandValidator : AbstractValidator<AcceptConsultationCommand>
{
    public AcceptConsultationCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ConsultantId).NotEmpty();
    }
}
