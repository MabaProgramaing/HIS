using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Replenishment;

/// <summary>
/// Shape checks for the par-level and kanban commands.
///
/// The par-above-reorder rule stays in the aggregate (<c>StockParLevel.Validate</c>) rather than
/// being duplicated here: it is an invariant of the entity, true no matter how the entity is
/// constructed, and a rule stated twice eventually gets changed once.
/// </summary>
public sealed class CreateStockParLevelCommandValidator : AbstractValidator<CreateStockParLevelCommand>
{
    public CreateStockParLevelCommandValidator()
    {
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Method).IsInEnum();

        RuleFor(x => x.ReorderPoint).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ParQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SafetyStock).GreaterThanOrEqualTo(0).When(x => x.SafetyStock.HasValue);

        RuleFor(x => x.Notes).MaximumLength(512);
    }
}

public sealed class UpdateStockParLevelCommandValidator : AbstractValidator<UpdateStockParLevelCommand>
{
    public UpdateStockParLevelCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ReorderPoint).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ParQuantity).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SafetyStock).GreaterThanOrEqualTo(0).When(x => x.SafetyStock.HasValue);
        RuleFor(x => x.Notes).MaximumLength(512);
    }
}

public sealed class DeactivateStockParLevelCommandValidator : AbstractValidator<DeactivateStockParLevelCommand>
{
    public DeactivateStockParLevelCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class CreateKanbanBinCommandValidator : AbstractValidator<CreateKanbanBinCommand>
{
    public CreateKanbanBinCommandValidator()
    {
        RuleFor(x => x.StockParLevelId).NotEmpty();
        RuleFor(x => x.BinCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.BinQuantity).GreaterThan(0);
    }
}

public sealed class EmptyKanbanBinCommandValidator : AbstractValidator<EmptyKanbanBinCommand>
{
    public EmptyKanbanBinCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class MarkKanbanBinReplenishingCommandValidator : AbstractValidator<MarkKanbanBinReplenishingCommand>
{
    public MarkKanbanBinReplenishingCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class RefillKanbanBinCommandValidator : AbstractValidator<RefillKanbanBinCommand>
{
    public RefillKanbanBinCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class AcceptReplenishmentSuggestionCommandValidator : AbstractValidator<AcceptReplenishmentSuggestionCommand>
{
    public AcceptReplenishmentSuggestionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.FacilityId).NotEmpty();
        RuleFor(x => x.OverrideQuantity).GreaterThan(0m).When(x => x.OverrideQuantity.HasValue);

        // Spec §19.3 requires an override to preserve the reason as well as the original number; a
        // quantity changed without one leaves nobody able to judge whether the planner was right.
        RuleFor(x => x.OverrideReason)
            .NotEmpty()
            .When(x => x.OverrideQuantity.HasValue)
            .WithMessage("Say why the recommended quantity is being changed.");

        RuleFor(x => x.OverrideReason).MaximumLength(1024);
    }
}

public sealed class DismissReplenishmentSuggestionCommandValidator : AbstractValidator<DismissReplenishmentSuggestionCommand>
{
    public DismissReplenishmentSuggestionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1024);
    }
}
