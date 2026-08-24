using FluentValidation;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.RejectCompensationChangeRequest;

public sealed class RejectCompensationChangeRequestCommandValidator : AbstractValidator<RejectCompensationChangeRequestCommand>
{
    public RejectCompensationChangeRequestCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ApproverId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
    }
}
