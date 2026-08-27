using FluentValidation;

namespace GreenLand.Application.Features.Emr.Patients.Commands.UpdatePatientExtendedDemographics;

public sealed class UpdatePatientExtendedDemographicsCommandValidator : AbstractValidator<UpdatePatientExtendedDemographicsCommand>
{
    public UpdatePatientExtendedDemographicsCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.PassportNumber).MaximumLength(50);
        RuleFor(x => x.ExternalIdentifiers).MaximumLength(1000);
        RuleFor(x => x.ArabicName).MaximumLength(300);
        RuleFor(x => x.SecondaryPhoneNumber).MaximumLength(32);
        RuleFor(x => x.Country).MaximumLength(100);
        RuleFor(x => x.EmergencyContactName).MaximumLength(200);
        RuleFor(x => x.EmergencyContactRelation).MaximumLength(100);
        RuleFor(x => x.EmergencyContactPhone).MaximumLength(32);
        RuleFor(x => x.GuardianName).MaximumLength(200);
        RuleFor(x => x.GuardianRelation).MaximumLength(100);
        RuleFor(x => x.GuardianPhone).MaximumLength(32);
        RuleFor(x => x.GuardianAuthorizationInfo).MaximumLength(1000);
    }
}
