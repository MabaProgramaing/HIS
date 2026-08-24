using FluentValidation;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ShiftMarketplace.Commands.CreateShiftSwapRequest;

public sealed class CreateShiftSwapRequestCommandValidator : AbstractValidator<CreateShiftSwapRequestCommand>
{
    public CreateShiftSwapRequestCommandValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.RequesterEmployeeId).NotEmpty();
        RuleFor(x => x.RequesterEntryId).NotEmpty();
        RuleFor(x => x.TargetEmployeeId).NotEmpty();
        RuleFor(x => x.TargetEntryId).NotEmpty().When(x => x.Type == ShiftSwapType.Swap)
            .WithMessage("A swap request must name the target's roster entry given up in exchange.");
        RuleFor(x => x.Reason).MaximumLength(1000);
    }
}
