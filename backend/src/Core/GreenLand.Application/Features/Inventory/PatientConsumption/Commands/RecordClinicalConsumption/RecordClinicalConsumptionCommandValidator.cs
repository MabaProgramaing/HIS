using FluentValidation;

namespace GreenLand.Application.Features.Inventory.PatientConsumption.Commands.RecordClinicalConsumption;

/// <summary>
/// The wire contract's own rules, answered before any handler runs: a message with no id cannot be
/// made idempotent, and one with nothing to deduct or nowhere to deduct it from is not a consumption.
/// </summary>
public sealed class RecordClinicalConsumptionCommandValidator : AbstractValidator<RecordClinicalConsumptionCommand>
{
    public RecordClinicalConsumptionCommandValidator()
    {
        RuleFor(x => x.Message).NotNull();

        When(x => x.Message is not null, () =>
        {
            RuleFor(x => x.Message.MessageId).NotEmpty()
                .WithMessage("An inbound message needs an id for idempotency.");
            RuleFor(x => x.Message.SourceSystem).NotEmpty().MaximumLength(50);
            RuleFor(x => x.Message.ItemId).NotEmpty();
            RuleFor(x => x.Message.SourceWarehouseId).NotEmpty();
            RuleFor(x => x.Message.Quantity).GreaterThan(0)
                .WithMessage("Consumed quantity must be positive.");
            RuleFor(x => x.Message.StockLotId).NotEqual(Guid.Empty).When(x => x.Message.StockLotId.HasValue);
            RuleFor(x => x.Message.StockSerialId).NotEqual(Guid.Empty).When(x => x.Message.StockSerialId.HasValue);
            RuleFor(x => x.Message.PatientId).NotEqual(Guid.Empty).When(x => x.Message.PatientId.HasValue);
        });
    }
}
