using FluentValidation;

namespace GreenLand.Application.Features.Billing.InventoryPosting.Commands.ReplayInventoryCostEvents;

public sealed class ReplayInventoryCostEventsCommandValidator : AbstractValidator<ReplayInventoryCostEventsCommand>
{
    public ReplayInventoryCostEventsCommandValidator()
    {
        RuleFor(x => x.MaxEvents).InclusiveBetween(1, 1000);
    }
}
