using FluentValidation;

namespace GreenLand.Application.Features.Emr.PregnancyRecords.Commands.ConcludePregnancyRecord;

public sealed class ConcludePregnancyRecordCommandValidator : AbstractValidator<ConcludePregnancyRecordCommand>
{
    public ConcludePregnancyRecordCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Outcome).MaximumLength(2000);
    }
}
