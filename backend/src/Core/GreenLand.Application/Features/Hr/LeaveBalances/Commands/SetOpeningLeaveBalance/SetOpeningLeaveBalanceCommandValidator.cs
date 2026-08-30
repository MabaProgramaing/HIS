using FluentValidation;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Commands.SetOpeningLeaveBalance;

public sealed class SetOpeningLeaveBalanceCommandValidator : AbstractValidator<SetOpeningLeaveBalanceCommand>
{
    public SetOpeningLeaveBalanceCommandValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.LeaveTypeId).NotEmpty();
        RuleFor(x => x.PolicyYear).GreaterThan(2000);
        RuleFor(x => x.OpeningBalance).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}
