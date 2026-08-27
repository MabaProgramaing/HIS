using FluentValidation;

namespace GreenLand.Application.Features.Hr.Committees.Commands.RecordCommitteeDecision;

public sealed class RecordCommitteeDecisionCommandValidator : AbstractValidator<RecordCommitteeDecisionCommand>
{
    public RecordCommitteeDecisionCommandValidator()
    {
        RuleFor(x => x.CommitteeMeetingId).NotEmpty();
        RuleFor(x => x.CaseReferenceType).NotEmpty().MaximumLength(64);
        RuleFor(x => x.CaseReferenceId).NotEmpty();
        RuleFor(x => x.DecisionSummary).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.DecisionOutcome).IsInEnum();
        RuleFor(x => x.RecordedByEmployeeId).NotEmpty();
    }
}
