using FluentValidation;

namespace GreenLand.Application.Features.Hr.Committees.Commands.AddCommitteeMember;

public sealed class AddCommitteeMemberCommandValidator : AbstractValidator<AddCommitteeMemberCommand>
{
    public AddCommitteeMemberCommandValidator()
    {
        RuleFor(x => x.CommitteeId).NotEmpty();
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.Role).IsInEnum();
    }
}
