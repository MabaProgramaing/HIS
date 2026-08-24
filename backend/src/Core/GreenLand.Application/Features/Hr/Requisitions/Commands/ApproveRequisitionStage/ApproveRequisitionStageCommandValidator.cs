using FluentValidation;

namespace GreenLand.Application.Features.Hr.Requisitions.Commands.ApproveRequisitionStage;

public sealed class ApproveRequisitionStageCommandValidator : AbstractValidator<ApproveRequisitionStageCommand>
{
    public ApproveRequisitionStageCommandValidator()
    {
        RuleFor(x => x.RequisitionId).NotEmpty();
        RuleFor(x => x.ApproverId).NotEmpty();
        RuleFor(x => x.Comments).MaximumLength(2000);
    }
}
