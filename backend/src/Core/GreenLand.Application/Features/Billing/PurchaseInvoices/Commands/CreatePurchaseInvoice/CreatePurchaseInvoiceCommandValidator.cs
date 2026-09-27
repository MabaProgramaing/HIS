using FluentValidation;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;

public sealed class CreatePurchaseInvoiceCommandValidator : AbstractValidator<CreatePurchaseInvoiceCommand>
{
    public CreatePurchaseInvoiceCommandValidator()
    {
        RuleFor(x => x.SupplierId).NotEmpty();
        RuleFor(x => x.FiscalPeriodId).NotEmpty();
        RuleFor(x => x.CurrencyCode).Length(3).When(x => x.CurrencyCode is not null);
        RuleFor(x => x.ExchangeRate).GreaterThan(0m).When(x => x.ExchangeRate is not null);
        // Null means "resolve from the PurchaseInvoicePosted posting rule" (spec §83) -- only an
        // explicitly-empty guid is rejected here; PostingRuleResolver enforces that a real account
        // ends up available either way.
        RuleFor(x => x.PayableAccountId).NotEqual(Guid.Empty).When(x => x.PayableAccountId is not null);
        RuleFor(x => x.ExpenseAccountId).NotEqual(Guid.Empty).When(x => x.ExpenseAccountId is not null);
        RuleFor(x => x.TaxAccountId).NotEqual(Guid.Empty).When(x => x.TaxAccountId is not null);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.SupplierInvoiceNumber).MaximumLength(64);
        RuleFor(x => x.ContractId).NotEqual(Guid.Empty).When(x => x.ContractId is not null);
        RuleFor(x => x.DiscountRuleSetId).NotEqual(Guid.Empty).When(x => x.DiscountRuleSetId is not null);
        RuleFor(x => x.DiscountType).IsInEnum().When(x => x.DiscountType is not null);
        RuleFor(x => x.DiscountValue).GreaterThanOrEqualTo(0m);
        RuleFor(x => x).Must(x => x.DiscountType is null || x.DiscountRuleSetId is null)
            .WithMessage("The invoice takes either a manual discount or a discount rule, not both.");

        RuleFor(x => x.Lines).NotEmpty().WithMessage("An invoice needs at least one line.");
        RuleFor(x => x.Lines.Count).LessThanOrEqualTo(500).When(x => x.Lines is not null);

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ItemId).NotEqual(Guid.Empty).When(l => l.ItemId is not null);
            line.RuleFor(l => l.Description).NotEmpty().When(l => l.ItemId is null)
                .WithMessage("A line without an item needs a description.");
            line.RuleFor(l => l.Description).MaximumLength(500);
            line.RuleFor(l => l.Quantity).GreaterThan(0m);
            line.RuleFor(l => l.UnitPrice).GreaterThan(0m);
            line.RuleFor(l => l.DiscountType).IsInEnum().When(l => l.DiscountType is not null);
            line.RuleFor(l => l.DiscountValue).GreaterThanOrEqualTo(0m);
            line.RuleFor(l => l.DiscountRuleSetId).NotEqual(Guid.Empty).When(l => l.DiscountRuleSetId is not null);
            line.RuleFor(l => l).Must(l => l.DiscountType is null || l.DiscountRuleSetId is null)
                .WithMessage("A line takes either a manual discount or a discount rule, not both.");
            line.RuleFor(l => l.ExpenseAccountId).NotEqual(Guid.Empty).When(l => l.ExpenseAccountId is not null);
            line.RuleFor(l => l).Must(l => l.TaxCodeId is null || l.TaxGroupId is null)
                .WithMessage("A line takes either a tax code or a tax group, not both.");
        });
    }
}
