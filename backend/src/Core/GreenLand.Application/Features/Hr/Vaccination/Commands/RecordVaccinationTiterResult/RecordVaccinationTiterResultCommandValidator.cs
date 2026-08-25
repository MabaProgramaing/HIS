using FluentValidation;

namespace GreenLand.Application.Features.Hr.Vaccination.Commands.RecordVaccinationTiterResult;

public sealed class RecordVaccinationTiterResultCommandValidator : AbstractValidator<RecordVaccinationTiterResultCommand>
{
    public RecordVaccinationTiterResultCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.TiterResult).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ImmunityStatus).IsInEnum();
    }
}
