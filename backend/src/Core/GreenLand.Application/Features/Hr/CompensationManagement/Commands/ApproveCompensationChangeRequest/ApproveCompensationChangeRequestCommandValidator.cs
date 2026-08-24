using FluentValidation;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.ApproveCompensationChangeRequest;

public sealed class ApproveCompensationChangeRequestCommandValidator : AbstractValidator<ApproveCompensationChangeRequestCommand>
{
    public ApproveCompensationChangeRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ApproverId).NotEmpty();
        RuleFor(x => x.Comments).MaximumLength(1000);
    }
}
