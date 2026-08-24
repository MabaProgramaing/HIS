using FluentValidation;

namespace GreenLand.Application.Features.Hr.Vaccination.Commands.CreateVaccinationRecord;

public sealed class CreateVaccinationRecordCommandValidator : AbstractValidator<CreateVaccinationRecordCommand>
{
    public CreateVaccinationRecordCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.VaccineName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DoseNumber).GreaterThanOrEqualTo(1);
        RuleFor(x => x.AdministeredBy).MaximumLength(256);
        RuleFor(x => x.BatchLotNumber).MaximumLength(100);
        RuleFor(x => x.BoosterDueDate).GreaterThanOrEqualTo(x => x.DateAdministered).When(x => x.BoosterDueDate is not null);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
