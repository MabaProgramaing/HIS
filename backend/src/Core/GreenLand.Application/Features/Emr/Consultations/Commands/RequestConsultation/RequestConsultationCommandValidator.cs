using FluentValidation;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.RequestConsultation;

public sealed class RequestConsultationCommandValidator : AbstractValidator<RequestConsultationCommand>
{
    public RequestConsultationCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.EncounterId).NotEmpty();
        RuleFor(x => x.RequestedSpecialty).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ClinicalQuestion).NotEmpty().MaximumLength(1000);
    }
}
