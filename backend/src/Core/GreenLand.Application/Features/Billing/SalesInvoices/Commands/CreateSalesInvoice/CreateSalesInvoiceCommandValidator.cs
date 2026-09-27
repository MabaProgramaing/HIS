using FluentValidation;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;

public sealed class CreateSalesInvoiceCommandValidator : AbstractValidator<CreateSalesInvoiceCommand>
{
    public CreateSalesInvoiceCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.CurrencyCode).Length(3).When(x => x.CurrencyCode is not null);
        RuleFor(x => x.ExchangeRate).GreaterThan(0m).When(x => x.ExchangeRate is not null);
        // Null means "resolve from the SalesInvoicePosted posting rule" (spec §83) -- only an
        // explicitly-empty guid is rejected here; PostingRuleResolver enforces that a real account
        // ends up available either way.
        RuleFor(x => x.ReceivableAccountId).NotEqual(Guid.Empty).When(x => x.ReceivableAccountId is not null);
        RuleFor(x => x.RevenueAccountId).NotEqual(Guid.Empty).When(x => x.RevenueAccountId is not null);
        RuleFor(x => x.TaxAccountId).NotEqual(Guid.Empty).When(x => x.TaxAccountId is not null);
        RuleFor(x => x.Description).MaximumLength(1000);

        RuleFor(x => x.ContractId).NotEqual(Guid.Empty).When(x => x.ContractId is not null);
        RuleFor(x => x.DiscountRuleSetId).NotEqual(Guid.Empty).When(x => x.DiscountRuleSetId is not null);
        RuleFor(x => x.DiscountType).IsInEnum().When(x => x.DiscountType is not null);
        RuleFor(x => x.DiscountValue).GreaterThanOrEqualTo(0m);
        RuleFor(x => x).Must(x => x.DiscountType is null || x.DiscountRuleSetId is null)
            .WithMessage("The invoice takes either a manual discount or a discount rule, not both.");

        RuleFor(x => x.Lines).NotEmpty().WithMessage("An invoice needs at least one line.");
        RuleFor(x => x.Lines.Count).LessThanOrEqualTo(500).When(x => x.Lines is not null);

        RuleForEach(x => x.Lines).SetValidator(new SalesLineInputValidator());
    }
}

/// <summary>One sales line as keyed -- shared by invoices, quotations and sales orders, which take the same lines.</summary>
public sealed class SalesLineInputValidator : AbstractValidator<SalesInvoiceLineInput>
{
    public SalesLineInputValidator()
    {
        RuleFor(l => l.ItemId).NotEqual(Guid.Empty).When(l => l.ItemId is not null);
        RuleFor(l => l.Description).NotEmpty().When(l => l.ItemId is null)
            .WithMessage("A line without an item needs a description.");
        RuleFor(l => l.Description).MaximumLength(500);
        RuleFor(l => l.Quantity).GreaterThan(0m);
        RuleFor(l => l.UnitPrice).GreaterThan(0m);
        RuleFor(l => l.DiscountType).IsInEnum().When(l => l.DiscountType is not null);
        RuleFor(l => l.DiscountValue).GreaterThanOrEqualTo(0m);
        RuleFor(l => l.DiscountRuleSetId).NotEqual(Guid.Empty).When(l => l.DiscountRuleSetId is not null);
        RuleFor(l => l).Must(l => l.DiscountType is null || l.DiscountRuleSetId is null)
            .WithMessage("A line takes either a manual discount or a discount rule, not both.");
        RuleFor(l => l.RevenueAccountId).NotEqual(Guid.Empty).When(l => l.RevenueAccountId is not null);
        RuleFor(l => l).Must(l => l.TaxCodeId is null || l.TaxGroupId is null)
            .WithMessage("A line takes either a tax code or a tax group, not both.");
    }
}
