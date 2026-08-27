using FluentValidation;

namespace GreenLand.Application.Features.Hr.StaffingPools.Commands.CreateStaffingPool;

public sealed class CreateStaffingPoolCommandValidator : AbstractValidator<CreateStaffingPoolCommand>
{
    public CreateStaffingPoolCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}
