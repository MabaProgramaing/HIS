using FluentValidation;

namespace GreenLand.Application.Features.Hr.Employees.Commands.TransferEmployee;

public sealed class TransferEmployeeCommandValidator : AbstractValidator<TransferEmployeeCommand>
{
    public TransferEmployeeCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.NewPositionId).NotEmpty();
        RuleFor(x => x.Fte).GreaterThan(0).LessThanOrEqualTo(1);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}
