using FluentValidation;

namespace GreenLand.Application.Features.Emr.Immunizations.Commands.RecordImmunization;

public sealed class RecordImmunizationCommandValidator : AbstractValidator<RecordImmunizationCommand>
{
    public RecordImmunizationCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.VaccineName).NotEmpty().When(x => x.VaccineItemId is null)
            .WithMessage("Either a vaccine reference or a vaccine name is required.");
        RuleFor(x => x.VaccineName).MaximumLength(300);
        RuleFor(x => x.DoseNumber).GreaterThan(0).When(x => x.DoseNumber is not null);
        RuleFor(x => x.Dose).MaximumLength(100);
        RuleFor(x => x.DoseValue).GreaterThan(0).When(x => x.DoseValue is not null);
        RuleFor(x => x.DoseUnitItemId).NotNull().When(x => x.DoseValue is not null)
            .WithMessage("A dose value needs a dose unit.");
        RuleFor(x => x.DoseValue).NotNull().When(x => x.DoseUnitItemId is not null)
            .WithMessage("A dose unit needs a dose value.");
        RuleFor(x => x.Route).MaximumLength(100);
        RuleFor(x => x.Site).MaximumLength(200);
        RuleFor(x => x.Manufacturer).MaximumLength(200);
        RuleFor(x => x.BatchNumber).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
