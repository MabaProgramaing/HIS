using FluentValidation;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.RecordCycleCountLines;

public sealed class RecordCycleCountLinesCommandValidator : AbstractValidator<RecordCycleCountLinesCommand>
{
    public RecordCycleCountLinesCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty();

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.LineId).NotEmpty();
            line.RuleFor(l => l.CountedQuantity).GreaterThanOrEqualTo(0);
        });
    }
}
