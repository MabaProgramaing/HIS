using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Employees.Commands.TransferEmployee;

public sealed class TransferEmployeeCommandValidator : AbstractValidator<TransferEmployeeCommand>
{
    public TransferEmployeeCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.NewPositionId).NotEmpty();
        RuleFor(x => x.Fte).GreaterThan(0).LessThanOrEqualTo(1);
        RuleFor(x => x.Reason).MaximumLength(500);

        RuleFor(x => x.ChangeType)
            .IsInEnum()
            .NotEqual(AssignmentChangeType.Promotion)
            .WithMessage("Use the promote-employee endpoint for promotions.")
            .When(x => x.ChangeType is not null);
    }
}
