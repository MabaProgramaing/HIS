using FluentValidation;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Consents.Commands;

public sealed class CaptureConsentCommandValidator : AbstractValidator<CaptureConsentCommand>
{
    public CaptureConsentCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.ConsentTypeName).NotEmpty().When(x => x.ConsentTypeItemId is null)
            .WithMessage("Either a consent-type reference or a consent type is required.");
        RuleFor(x => x.ConsentTypeName).MaximumLength(300);
        RuleFor(x => x.GivenBy).IsInEnum();
        RuleFor(x => x.GuardianName).NotEmpty().When(x => x.GivenBy == ConsentGivenBy.Guardian)
            .WithMessage("Guardian name is required when a guardian consents.");
        RuleFor(x => x.GuardianName).MaximumLength(200);
        RuleFor(x => x.Version).GreaterThan(0);
        RuleFor(x => x.WitnessName).MaximumLength(200);
        RuleFor(x => x.SignatureReference).MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
