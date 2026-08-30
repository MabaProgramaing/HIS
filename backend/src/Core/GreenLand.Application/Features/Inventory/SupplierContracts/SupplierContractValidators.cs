using FluentValidation;

namespace GreenLand.Application.Features.Inventory.SupplierContracts;

/// <summary>
/// Shape checks for the contract commands. The lengths here are the ones in the EF configuration: a
/// validator that disagrees with its column rejects input the database would have taken, which is
/// worse than having none.
/// </summary>
public sealed class CreateSupplierContractCommandValidator : AbstractValidator<CreateSupplierContractCommand>
{
    public CreateSupplierContractCommandValidator()
    {
        RuleFor(x => x.ContractNumber).NotEmpty().MaximumLength(64);
        RuleFor(x => x.SupplierId).NotEmpty();

        // ISO 4217 codes are three characters, and so is the column.
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);

        RuleFor(x => x.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo.HasValue)
            .WithMessage("The contract ends before it starts.");

        RuleFor(x => x.PaymentTerms).MaximumLength(512);
        RuleFor(x => x.DeliveryTerms).MaximumLength(512);
        RuleFor(x => x.Notes).MaximumLength(2048);
    }
}

public sealed class AddSupplierContractLineCommandValidator : AbstractValidator<AddSupplierContractLineCommand>
{
    public AddSupplierContractLineCommandValidator()
    {
        RuleFor(x => x.ContractId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.ContractPrice).GreaterThanOrEqualTo(0m);
        RuleFor(x => x.MinimumOrderQuantity).GreaterThan(0m).When(x => x.MinimumOrderQuantity.HasValue);

        RuleFor(x => x.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo.HasValue)
            .WithMessage("The price ends before it starts.");

        RuleFor(x => x.SubstituteItemId)
            .NotEqual(x => x.ItemId)
            .When(x => x.SubstituteItemId.HasValue)
            .WithMessage("An item cannot be its own substitute.");
    }
}

public sealed class AddVolumeBreakCommandValidator : AbstractValidator<AddVolumeBreakCommand>
{
    public AddVolumeBreakCommandValidator()
    {
        RuleFor(x => x.ContractId).NotEmpty();
        RuleFor(x => x.LineId).NotEmpty();
        RuleFor(x => x.MinimumQuantity).GreaterThan(0m);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0m);
    }
}

public sealed class RepriceSupplierContractLineCommandValidator : AbstractValidator<RepriceSupplierContractLineCommand>
{
    public RepriceSupplierContractLineCommandValidator()
    {
        RuleFor(x => x.ContractId).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.NewPrice).GreaterThanOrEqualTo(0m);
    }
}

public sealed class TerminateSupplierContractCommandValidator : AbstractValidator<TerminateSupplierContractCommand>
{
    public TerminateSupplierContractCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();

        // Required as well as bounded: ending an agreement with no recorded reason is exactly what
        // somebody will be asked about later and unable to answer.
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1024);
    }
}

public sealed class SetSupplierStandingCommandValidator : AbstractValidator<SetSupplierStandingCommand>
{
    public SetSupplierStandingCommandValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.Standing).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(1024);
    }
}
