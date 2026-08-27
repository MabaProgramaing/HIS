using FluentValidation;

namespace GreenLand.Application.Features.Emr.PregnancyRecords.Commands.CreatePregnancyRecord;

public sealed class CreatePregnancyRecordCommandValidator : AbstractValidator<CreatePregnancyRecordCommand>
{
    public CreatePregnancyRecordCommandValidator()
    {
        RuleFor(x => x.PatientId).NotEmpty();
        RuleFor(x => x.Gravidity).GreaterThanOrEqualTo(1);
        RuleFor(x => x.Parity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}
