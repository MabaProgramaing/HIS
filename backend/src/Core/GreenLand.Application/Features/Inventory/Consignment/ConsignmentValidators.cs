using FluentValidation;

namespace GreenLand.Application.Features.Inventory.Consignment;

/// <summary>
/// Shape checks for the consignment commands.
///
/// <c>CurrencyCode</c> is the one that mattered most: the domain trims and upper-cases it but never
/// checked its length, and the column is three characters. A four-character code used to reach EF
/// and come back as a 500 rather than a validation failure.
/// </summary>
public sealed class CreateConsignmentAgreementCommandValidator : AbstractValidator<CreateConsignmentAgreementCommand>
{
    public CreateConsignmentAgreementCommandValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Model).IsInEnum();

        RuleFor(x => x.ExternalReference).MaximumLength(128);
        RuleFor(x => x.Notes).MaximumLength(1024);
        RuleFor(x => x.SettlementDays).GreaterThanOrEqualTo(0).When(x => x.SettlementDays.HasValue);

        RuleFor(x => x.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo.HasValue)
            .WithMessage("The agreement cannot end before it starts.");
    }
}

public sealed class AddConsignmentLineCommandValidator : AbstractValidator<AddConsignmentLineCommand>
{
    public AddConsignmentLineCommandValidator()
    {
        RuleFor(x => x.AgreementId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);

        // ISO 4217 codes are three characters, and so is the column.
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);

        RuleFor(x => x.TargetQuantity).GreaterThanOrEqualTo(0).When(x => x.TargetQuantity.HasValue);
        RuleFor(x => x.ReorderPoint).GreaterThanOrEqualTo(0).When(x => x.ReorderPoint.HasValue);
    }
}

public sealed class RemoveConsignmentLineCommandValidator : AbstractValidator<RemoveConsignmentLineCommand>
{
    public RemoveConsignmentLineCommandValidator()
    {
        RuleFor(x => x.AgreementId).NotEmpty();
        RuleFor(x => x.LineId).NotEmpty();
    }
}

public sealed class ActivateConsignmentAgreementCommandValidator : AbstractValidator<ActivateConsignmentAgreementCommand>
{
    public ActivateConsignmentAgreementCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class SuspendConsignmentAgreementCommandValidator : AbstractValidator<SuspendConsignmentAgreementCommand>
{
    public SuspendConsignmentAgreementCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class TerminateConsignmentAgreementCommandValidator : AbstractValidator<TerminateConsignmentAgreementCommand>
{
    public TerminateConsignmentAgreementCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(512);
    }
}

public sealed class MarkLotConsignedCommandValidator : AbstractValidator<MarkLotConsignedCommand>
{
    public MarkLotConsignedCommandValidator()
    {
        RuleFor(x => x.StockLotId).NotEmpty();
        RuleFor(x => x.AgreementId).NotEmpty();
    }
}

public sealed class RecordConsignmentConsumptionCommandValidator : AbstractValidator<RecordConsignmentConsumptionCommand>
{
    public RecordConsignmentConsumptionCommandValidator()
    {
        RuleFor(x => x.StockLotId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
    }
}

public sealed class InvoiceConsignmentConsumptionCommandValidator : AbstractValidator<InvoiceConsignmentConsumptionCommand>
{
    public InvoiceConsignmentConsumptionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.SupplierInvoiceReference).NotEmpty().MaximumLength(64);
    }
}

public sealed class SettleConsignmentConsumptionCommandValidator : AbstractValidator<SettleConsignmentConsumptionCommand>
{
    public SettleConsignmentConsumptionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}

public sealed class DisputeConsignmentConsumptionCommandValidator : AbstractValidator<DisputeConsignmentConsumptionCommand>
{
    public DisputeConsignmentConsumptionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(512);
    }
}
