using FluentValidation;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.MedicationAdministrations.Commands;

public sealed class ScheduleMedicationAdministrationCommandValidator : AbstractValidator<ScheduleMedicationAdministrationCommand>
{
    public ScheduleMedicationAdministrationCommandValidator()
    {
        RuleFor(x => x.MedicationOrderId).NotEmpty();
    }
}

public sealed class CorrectMedicationAdministrationCommandValidator : AbstractValidator<CorrectMedicationAdministrationCommand>
{
    public CorrectMedicationAdministrationCommandValidator()
    {
        RuleFor(x => x.AdministrationId).NotEmpty();
    }
}

public sealed class RecordAdministrationNotGivenCommandValidator : AbstractValidator<RecordAdministrationNotGivenCommand>
{
    public RecordAdministrationNotGivenCommandValidator()
    {
        RuleFor(x => x.AdministrationId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum()
            .Must(s => s is not (MedicationAdministrationStatus.Scheduled or MedicationAdministrationStatus.Given))
            .WithMessage("A not-given outcome requires a not-given status.");
        RuleFor(x => x.Reason).NotEmpty().When(x => x.ReasonItemId is null)
            .WithMessage("Either a reason reference or a reason is required.");
        RuleFor(x => x.Reason).MaximumLength(1000);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
