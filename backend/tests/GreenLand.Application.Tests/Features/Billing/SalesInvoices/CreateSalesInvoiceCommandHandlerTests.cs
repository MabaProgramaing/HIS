using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.SalesInvoices;

public class CreateSalesInvoiceCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _customerId;
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _receivableAccountId;
    private readonly Guid _revenueAccountId;
    private readonly Guid _headerAccountId;

    public CreateSalesInvoiceCommandHandlerTests()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var header = Account.Create("1000", "Assets", AccountType.Asset, isPostingAccount: false);

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue, header);
        _fixture.DbContext.SaveChanges();

        _customerId = customer.Id;
        _fiscalPeriodId = fiscalPeriod.Id;
        _receivableAccountId = receivable.Id;
        _revenueAccountId = revenue.Id;
        _headerAccountId = header.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateSalesInvoiceCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private CreateSalesInvoiceCommand ValidCommand() => new(
        _customerId, _fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _revenueAccountId, null, "Consulting", [TestInvoices.SalesLine(500m)]);

    private async Task<(Guid TaxCodeId, Guid TaxPayableId)> SeedTaxAsync(bool withPostingRuleTaxAccount)
    {
        var taxPayable = Account.Create("2300", "VAT Payable", AccountType.Liability, isPostingAccount: true);
        var vat = TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null);
        _fixture.DbContext.Accounts.Add(taxPayable);
        _fixture.DbContext.TaxCodes.Add(vat);

        if (withPostingRuleTaxAccount)
            _fixture.DbContext.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, null, null, taxPayable.Id));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
        return (vat.Id, taxPayable.Id);
    }

    [Fact]
    public async Task Handle_SeveralLines_StoresEveryLineAndTheTotals()
    {
        var (vatId, taxPayableId) = await SeedTaxAsync(withPostingRuleTaxAccount: false);
        var command = ValidCommand() with
        {
            TaxAccountId = taxPayableId,
            Lines =
            [
                new SalesInvoiceLineInput(null, "Consultation", 2m, 150m, null, 0m, null, vatId, null),
                new SalesInvoiceLineInput(null, "Dressing", 4m, 25m, InvoiceDiscountType.Percentage, 10m, null, null, null),
            ],
        };

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var invoice = await _fixture.DbContext.SalesInvoices.Include(i => i.Lines).FirstAsync(i => i.Id == result.Value);
        Assert.Equal(2, invoice.Lines.Count);
        Assert.Equal(400m, invoice.Subtotal);
        Assert.Equal(10m, invoice.DiscountTotal);
        Assert.Equal(45m, invoice.TaxTotal);
        Assert.Equal(435m, invoice.Amount);
        Assert.Equal(taxPayableId, invoice.TaxAccountId);
    }

    [Fact]
    public async Task Handle_TaxedLineWithoutExplicitTaxAccount_UsesThePostingRulesTaxAccount()
    {
        var (vatId, taxPayableId) = await SeedTaxAsync(withPostingRuleTaxAccount: true);
        var command = ValidCommand() with { Lines = [new SalesInvoiceLineInput(null, "Consultation", 1m, 100m, null, 0m, null, vatId, null)] };

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == result.Value);
        Assert.Equal(taxPayableId, invoice.TaxAccountId);
        Assert.Equal(115m, invoice.Amount);
    }

    [Fact]
    public async Task Handle_TaxedLineWithNoTaxAccountAnywhere_Fails()
    {
        var (vatId, _) = await SeedTaxAsync(withPostingRuleTaxAccount: false);
        var command = ValidCommand() with { Lines = [new SalesInvoiceLineInput(null, "Consultation", 1m, 100m, null, 0m, null, vatId, null)] };

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PostingRule.NoAccountConfigured", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_InactiveTaxCode_Fails()
    {
        var (vatId, taxPayableId) = await SeedTaxAsync(withPostingRuleTaxAccount: false);
        var vat = await _fixture.DbContext.TaxCodes.FirstAsync(t => t.Id == vatId);
        vat.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = ValidCommand() with
        {
            TaxAccountId = taxPayableId,
            Lines = [new SalesInvoiceLineInput(null, "Consultation", 1m, 100m, null, 0m, null, vatId, null)],
        };

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("InvoiceTax.InvalidTaxCode", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_UnknownItem_Fails()
    {
        var command = ValidCommand() with { Lines = [new SalesInvoiceLineInput(Guid.NewGuid(), null, 1m, 100m, null, 0m, null, null, null)] };

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.InvalidItem", result.FirstError.Code);
    }

    [Fact]
    public void Validator_NoLines_IsInvalid()
    {
        var result = new CreateSalesInvoiceCommandValidator().Validate(ValidCommand() with { Lines = [] });

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validator_LineWithBothTaxCodeAndTaxGroup_IsInvalid()
    {
        var command = ValidCommand() with { Lines = [new SalesInvoiceLineInput(null, "X", 1m, 1m, null, 0m, null, Guid.NewGuid(), Guid.NewGuid())] };

        var result = new CreateSalesInvoiceCommandValidator().Validate(command);

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Handle_ValidCommand_CreatesDraftInvoice()
    {
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == result.Value);
        Assert.Equal(SalesInvoiceStatus.Draft, invoice.Status);
        Assert.Equal(500m, invoice.Amount);
        Assert.False(string.IsNullOrWhiteSpace(invoice.Number));
    }

    [Fact]
    public async Task Handle_NonExistentCustomer_FailsValidation()
    {
        var command = new CreateSalesInvoiceCommand(
            Guid.NewGuid(), _fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _revenueAccountId, null, null, [TestInvoices.SalesLine(500m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.InvalidCustomer", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_HeaderAccountAsReceivable_FailsValidation()
    {
        var command = new CreateSalesInvoiceCommand(
            _customerId, _fiscalPeriodId, new DateOnly(2026, 1, 15), _headerAccountId, _revenueAccountId, null, null, [TestInvoices.SalesLine(500m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.InvalidAccount", result.FirstError.Code);
    }

    /// <summary>Spec §83: a caller that leaves both accounts unspecified gets them from the
    /// configured "SalesInvoicePosted" posting rule instead of failing.</summary>
    [Fact]
    public async Task Handle_AccountsOmitted_ResolvesFromConfiguredPostingRule()
    {
        var rule = PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, _receivableAccountId, _revenueAccountId, null);
        _fixture.DbContext.PostingRules.Add(rule);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateSalesInvoiceCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 15), null, null, null, null, [TestInvoices.SalesLine(500m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == result.Value);
        Assert.Equal(_receivableAccountId, invoice.ReceivableAccountId);
        Assert.Equal(_revenueAccountId, invoice.RevenueAccountId);
    }

    [Fact]
    public async Task Handle_AccountsOmitted_NoRuleConfigured_FailsClearly()
    {
        var command = new CreateSalesInvoiceCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 15), null, null, null, null, [TestInvoices.SalesLine(500m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PostingRule.NoAccountConfigured", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_OneAccountExplicit_OtherFromRule_BothAreUsed()
    {
        var otherRevenue = Account.Create("4100", "Other Revenue", AccountType.Revenue, isPostingAccount: true);
        _fixture.DbContext.Accounts.Add(otherRevenue);
        var rule = PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, _receivableAccountId, otherRevenue.Id, null);
        _fixture.DbContext.PostingRules.Add(rule);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // Explicit revenue account overrides the rule's own; receivable still comes from the rule.
        var command = new CreateSalesInvoiceCommand(_customerId, _fiscalPeriodId, new DateOnly(2026, 1, 15), null, _revenueAccountId, null, null, [TestInvoices.SalesLine(500m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == result.Value);
        Assert.Equal(_receivableAccountId, invoice.ReceivableAccountId);
        Assert.Equal(_revenueAccountId, invoice.RevenueAccountId);
    }

    public void Dispose() => _fixture.Dispose();
}
