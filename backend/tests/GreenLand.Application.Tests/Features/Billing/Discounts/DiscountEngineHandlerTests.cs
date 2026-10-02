using GreenLand.Application.Features.Billing.CustomerGroups.Commands.SetCustomerGroupActive;
using GreenLand.Application.Features.Billing.Customers.Commands.AssignCustomerGroup;
using GreenLand.Application.Features.Billing.Discounts.Commands.AddDiscountRule;
using GreenLand.Application.Features.Billing.Discounts.Commands.CreateDiscountRuleSet;
using GreenLand.Application.Features.Billing.Discounts.Commands.SetDiscountCalculationPolicy;
using GreenLand.Application.Features.Billing.Discounts.Commands.SetDiscountRuleSetActive;
using GreenLand.Application.Features.Billing.Discounts.Queries.ListDiscountCalculationPolicies;
using GreenLand.Application.Features.Billing.Discounts.Queries.ListDiscountRuleSets;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Queries.ListSalesInvoices;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Discounts;

/// <summary>Spec §42-43 through the application layer: managing discount rule sets and the calculation
/// order, and invoices being priced by them when drafted and re-priced when posted.</summary>
public class DiscountEngineHandlerTests : IDisposable
{
    private static readonly DateOnly InvoiceDate = new(2026, 1, 15);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _customerId;
    private readonly Guid _wholesaleGroupId;
    private readonly Guid _supplierId;
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _receivableAccountId;
    private readonly Guid _revenueAccountId;
    private readonly Guid _taxPayableAccountId;
    private readonly Guid _payableAccountId;
    private readonly Guid _expenseAccountId;
    private readonly Guid _vatId;

    public DiscountEngineHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var wholesale = CustomerGroup.Create("WHOLESALE", "Wholesale", "جملة");
        var customer = Customer.Create("CUST1", "Acme Corp", null, 0m, 30);
        customer.AssignGroup(wholesale.Id);
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var taxPayable = Account.Create("2300", "VAT Payable", AccountType.Liability, isPostingAccount: true);
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var vat = TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.CustomerGroups.Add(wholesale);
        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue, taxPayable, payable, expense);
        _fixture.DbContext.TaxCodes.Add(vat);
        _fixture.DbContext.SaveChanges();

        _customerId = customer.Id;
        _wholesaleGroupId = wholesale.Id;
        _supplierId = supplier.Id;
        _fiscalPeriodId = fiscalPeriod.Id;
        _receivableAccountId = receivable.Id;
        _revenueAccountId = revenue.Id;
        _taxPayableAccountId = taxPayable.Id;
        _payableAccountId = payable.Id;
        _expenseAccountId = expense.Id;
        _vatId = vat.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateDiscountRuleSetCommandHandler CreateSetHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private AddDiscountRuleCommandHandler AddRuleHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private CreateSalesInvoiceCommandHandler CreateSalesHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private PostSalesInvoiceCommandHandler PostSalesHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider(), new FakeCurrentUserService());

    private CreateSalesInvoiceCommand SalesInvoice(params SalesInvoiceLineInput[] lines) =>
        new(_customerId, _fiscalPeriodId, InvoiceDate, _receivableAccountId, _revenueAccountId, _taxPayableAccountId, null, lines);

    private CreateDiscountRuleSetCommand GroupSetCommand(string code = "WHOLESALE5") => new(
        code, "Wholesale 5%", "خصم الجملة", DiscountKind.CustomerGroup, DiscountDirection.Sales, DiscountApplication.Automatic,
        new DateOnly(2026, 1, 1), null, null, _wholesaleGroupId, null, null);

    private async Task SeedAsync(params DiscountRuleSet[] ruleSets)
    {
        _fixture.DbContext.DiscountRuleSets.AddRange(ruleSets);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    // --- Rule set administration ---

    [Fact]
    public async Task RuleSet_CreatedWithARule_ListsWithItsScopeAndRules()
    {
        var created = await CreateSetHandler().Handle(GroupSetCommand(), CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);

        var rule = await AddRuleHandler().Handle(
            new AddDiscountRuleCommand(created.Value, DiscountStage.Invoice, InvoiceDiscountType.Percentage, 5m, null, null, 0m, 1000m),
            CancellationToken.None);
        Assert.True(rule.IsSuccess, rule.IsFailure ? rule.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var listed = await new ListDiscountRuleSetsQueryHandler(_fixture.DbContext).Handle(new ListDiscountRuleSetsQuery(), CancellationToken.None);

        var set = Assert.Single(listed.Value);
        Assert.Equal("WHOLESALE5", set.Code);
        Assert.Equal("خصم الجملة", set.NameAr);
        Assert.Equal("WHOLESALE", set.CustomerGroupCode);
        var listedRule = Assert.Single(set.Rules);
        Assert.Equal(1000m, listedRule.MinimumAmount);
    }

    [Fact]
    public async Task RuleSet_DuplicateCode_Conflicts()
    {
        await CreateSetHandler().Handle(GroupSetCommand("DUP"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await CreateSetHandler().Handle(GroupSetCommand("dup"), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("DiscountRuleSet.CodeTaken", second.FirstError.Code);
    }

    [Fact]
    public async Task RuleSet_ForADeactivatedGroup_IsRefused()
    {
        var deactivated = await new SetCustomerGroupActiveCommandHandler(_fixture.UnitOfWork)
            .Handle(new SetCustomerGroupActiveCommand(_wholesaleGroupId, false), CancellationToken.None);
        Assert.True(deactivated.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateSetHandler().Handle(GroupSetCommand(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("DiscountRuleSet.InvalidParty", result.FirstError.Code);
    }

    [Fact]
    public async Task RuleSet_WhoseKindIsNotSatisfied_IsRefused()
    {
        var command = GroupSetCommand() with { Kind = DiscountKind.Customer, CustomerGroupId = null };

        var result = await CreateSetHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("DiscountRuleSet.Invalid", result.FirstError.Code);
    }

    [Fact]
    public async Task Rule_AddedToADeactivatedSet_IsRefused()
    {
        var created = await CreateSetHandler().Handle(GroupSetCommand(), CancellationToken.None);
        await new SetDiscountRuleSetActiveCommandHandler(_fixture.UnitOfWork)
            .Handle(new SetDiscountRuleSetActiveCommand(created.Value, false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await AddRuleHandler().Handle(
            new AddDiscountRuleCommand(created.Value, DiscountStage.Invoice, InvoiceDiscountType.Percentage, 5m, null, null, 0m, 0m),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("DiscountRule.InactiveRuleSet", result.FirstError.Code);
    }

    [Fact]
    public async Task CalculationPolicy_IsCreatedThenReconfigured_AndTheOtherDirectionReportsTheDefault()
    {
        var handler = new SetDiscountCalculationPolicyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork);

        var created = await handler.Handle(new SetDiscountCalculationPolicyCommand(
            DiscountDirection.Sales, DiscountStage.Line, DiscountStage.Item, DiscountStage.Invoice, DiscountTaxBase.BeforeDiscount), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var updated = await handler.Handle(new SetDiscountCalculationPolicyCommand(
            DiscountDirection.Sales, DiscountStage.Invoice, DiscountStage.Line, DiscountStage.Item, DiscountTaxBase.AfterDiscount), CancellationToken.None);
        var duplicateStage = await handler.Handle(new SetDiscountCalculationPolicyCommand(
            DiscountDirection.Sales, DiscountStage.Line, DiscountStage.Line, DiscountStage.Item, DiscountTaxBase.AfterDiscount), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var policies = (await new ListDiscountCalculationPoliciesQueryHandler(_fixture.DbContext)
            .Handle(new ListDiscountCalculationPoliciesQuery(), CancellationToken.None)).Value;

        Assert.True(created.IsSuccess);
        Assert.True(updated.IsSuccess);
        Assert.Equal("DiscountCalculationPolicy.Invalid", duplicateStage.FirstError.Code);
        Assert.Equal(1, await _fixture.DbContext.DiscountCalculationPolicies.CountAsync());
        var sales = policies.Single(p => p.Direction == DiscountDirection.Sales);
        Assert.True(sales.IsConfigured);
        Assert.Equal(DiscountStage.Invoice, sales.FirstStage);
        var purchase = policies.Single(p => p.Direction == DiscountDirection.Purchase);
        Assert.False(purchase.IsConfigured);
        Assert.Equal(DiscountStage.Line, purchase.FirstStage);
    }

    [Fact]
    public async Task ListRuleSets_ForAnInvoice_OffersOnlyWhatCouldApplyToIt()
    {
        var expired = DiscountRuleSet.Create(
            "EXPIRED", "Expired", null, DiscountKind.Seasonal, DiscountDirection.Sales, DiscountApplication.Automatic,
            new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31));
        var retail = CustomerGroup.Create("RETAIL", "Retail", null);
        _fixture.DbContext.CustomerGroups.Add(retail);
        await SeedAsync(
            TestInvoices.PercentOff("GROUP", 5m, kind: DiscountKind.CustomerGroup, customerGroupId: _wholesaleGroupId),
            TestInvoices.PercentOff("COUPON", 10m, kind: DiscountKind.Coupon, application: DiscountApplication.OnRequest),
            TestInvoices.PercentOff("OTHERGROUP", 5m, kind: DiscountKind.CustomerGroup, customerGroupId: retail.Id),
            TestInvoices.PercentOff("SUPPLIER", 5m, kind: DiscountKind.Supplier, direction: DiscountDirection.Purchase, supplierId: _supplierId),
            expired);

        var listed = await new ListDiscountRuleSetsQueryHandler(_fixture.DbContext).Handle(
            new ListDiscountRuleSetsQuery(Direction: DiscountDirection.Sales, ApplicableOn: InvoiceDate, CustomerId: _customerId), CancellationToken.None);

        Assert.Equal(["COUPON", "GROUP"], listed.Value.Select(s => s.Code));
    }

    // --- Invoices priced by the engine ---

    [Fact]
    public async Task CreateSalesInvoice_AppliesTheGroupDiscountAutomatically_AndAPickedCouponToItsLine()
    {
        var group = TestInvoices.PercentOff("GROUP", 5m, kind: DiscountKind.CustomerGroup, customerGroupId: _wholesaleGroupId);
        var coupon = TestInvoices.PercentOff("COUPON10", 10m, DiscountStage.Line, DiscountKind.Coupon, application: DiscountApplication.OnRequest);
        await SeedAsync(group, coupon);

        var result = await CreateSalesHandler().Handle(
            SalesInvoice(TestInvoices.SalesLine(100m) with { DiscountRuleSetId = coupon.Id }, TestInvoices.SalesLine(200m)),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // Line 1: 100 - 10% coupon = 90. Then 5% of the 290 invoice = 14.5, shared 90:200 = 4.5 and 10.
        var invoice = (await new ListSalesInvoicesQueryHandler(_fixture.DbContext).Handle(new ListSalesInvoicesQuery(), CancellationToken.None)).Value.Single();
        var lines = invoice.Lines.OrderBy(l => l.LineNumber).ToList();
        Assert.Equal(10m, lines[0].Discount.LineDiscountAmount);
        Assert.Equal("COUPON10", lines[0].Discount.LineDiscountSource);
        Assert.Equal("COUPON10", lines[0].Discount.DiscountRuleSetCode);
        Assert.Equal([4.5m, 10m], lines.Select(l => l.Discount.InvoiceDiscountAmount));
        Assert.All(lines, l => Assert.Equal("GROUP", l.Discount.InvoiceDiscountSource));
        Assert.Equal(24.5m, invoice.DiscountTotal);
        Assert.Equal(275.5m, invoice.Amount);
    }

    [Fact]
    public async Task CreateSalesInvoice_ACouponForAnotherDirection_IsRefused()
    {
        var supplierDiscount = TestInvoices.PercentOff("SUPPLIER", 5m, DiscountStage.Line, DiscountKind.Supplier, DiscountDirection.Purchase, supplierId: _supplierId);
        await SeedAsync(supplierDiscount);

        var result = await CreateSalesHandler().Handle(
            SalesInvoice(TestInvoices.SalesLine(100m) with { DiscountRuleSetId = supplierDiscount.Id }), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.Invalid", result.FirstError.Code);
    }

    [Fact]
    public async Task PostSalesInvoice_CreditsRevenueNetOfDiscount_AndTaxesTheGrossWhenPolicySaysSo()
    {
        await new SetDiscountCalculationPolicyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork).Handle(
            new SetDiscountCalculationPolicyCommand(
                DiscountDirection.Sales, DiscountStage.Line, DiscountStage.Item, DiscountStage.Invoice, DiscountTaxBase.BeforeDiscount),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var created = await CreateSalesHandler().Handle(
            SalesInvoice(TestInvoices.SalesLine(1000m) with { TaxCodeId = _vatId }) with { DiscountType = InvoiceDiscountType.Percentage, DiscountValue = 10m },
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await PostSalesHandler().Handle(new PostSalesInvoiceCommand(created.Value), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // 1000 less 10% = 900 revenue; tax before discount = 15% of 1000 = 150; receivable 1050.
        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().FirstAsync(i => i.Id == created.Value);
        var entry = await _fixture.DbContext.JournalEntries.AsNoTracking().Include(e => e.Lines).FirstAsync(e => e.Id == invoice.JournalEntryId);
        Assert.Equal(1050m, entry.Lines.Single(l => l.AccountId == _receivableAccountId).DebitAmount);
        Assert.Equal(900m, entry.Lines.Single(l => l.AccountId == _revenueAccountId).CreditAmount);
        Assert.Equal(150m, entry.Lines.Single(l => l.AccountId == _taxPayableAccountId).CreditAmount);
        Assert.Equal(entry.Lines.Sum(l => l.DebitAmount), entry.Lines.Sum(l => l.CreditAmount));

        var taxTransaction = await _fixture.DbContext.TaxTransactions.AsNoTracking().SingleAsync();
        Assert.Equal(1000m, taxTransaction.TaxableAmount);
        Assert.Equal(150m, taxTransaction.TaxAmount);
    }

    [Fact]
    public async Task PostSalesInvoice_ADiscountThatStartedApplyingSinceDrafting_IsRefused()
    {
        var created = await CreateSalesHandler().Handle(SalesInvoice(TestInvoices.SalesLine(500m)), CancellationToken.None);
        Assert.True(created.IsSuccess);
        await SeedAsync(TestInvoices.PercentOff("GROUP", 5m, kind: DiscountKind.CustomerGroup, customerGroupId: _wholesaleGroupId));

        var posted = await PostSalesHandler().Handle(new PostSalesInvoiceCommand(created.Value), CancellationToken.None);

        Assert.True(posted.IsFailure);
        Assert.Equal("InvoicePricing.ConfigurationChanged", posted.FirstError.Code);
    }

    [Fact]
    public async Task PostSalesInvoice_CustomerLeftTheGroupSinceDrafting_IsRefused()
    {
        await SeedAsync(TestInvoices.PercentOff("GROUP", 5m, kind: DiscountKind.CustomerGroup, customerGroupId: _wholesaleGroupId));
        var created = await CreateSalesHandler().Handle(SalesInvoice(TestInvoices.SalesLine(500m)), CancellationToken.None);
        Assert.True(created.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var moved = await new AssignCustomerGroupCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new AssignCustomerGroupCommand(_customerId, null), CancellationToken.None);
        Assert.True(moved.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await PostSalesHandler().Handle(new PostSalesInvoiceCommand(created.Value), CancellationToken.None);

        Assert.True(posted.IsFailure);
        Assert.Equal("InvoicePricing.ConfigurationChanged", posted.FirstError.Code);
    }

    [Fact]
    public async Task CreatePurchaseInvoice_AppliesTheSuppliersOwnDiscount()
    {
        await SeedAsync(TestInvoices.PercentOff("SUPPLIER2", 2m, DiscountStage.Line, DiscountKind.Supplier, DiscountDirection.Purchase, supplierId: _supplierId));

        var result = await new CreatePurchaseInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreatePurchaseInvoiceCommand(
                _supplierId, _fiscalPeriodId, InvoiceDate, _payableAccountId, _expenseAccountId, null, null, [TestInvoices.PurchaseLine(500m)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        var invoice = await _fixture.DbContext.PurchaseInvoices.AsNoTracking().Include(i => i.Lines).FirstAsync(i => i.Id == result.Value);
        Assert.Equal(10m, invoice.Lines.Single().LineDiscountAmount);
        Assert.Equal(490m, invoice.Amount);
    }

    [Fact]
    public void Validator_ALineWithBothAManualDiscountAndARule_IsInvalid()
    {
        var command = SalesInvoice(TestInvoices.SalesLine(100m) with
        {
            DiscountType = InvoiceDiscountType.Percentage, DiscountValue = 5m, DiscountRuleSetId = Guid.NewGuid(),
        });

        Assert.False(new CreateSalesInvoiceCommandValidator().Validate(command).IsValid);
    }

    public void Dispose() => _fixture.Dispose();
}
