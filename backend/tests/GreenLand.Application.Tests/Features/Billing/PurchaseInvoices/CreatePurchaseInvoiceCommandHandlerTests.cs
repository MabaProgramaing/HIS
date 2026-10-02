using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PurchaseInvoices;

public class CreatePurchaseInvoiceCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _supplierId;
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _payableAccountId;
    private readonly Guid _expenseAccountId;
    private readonly Guid _headerAccountId;

    public CreatePurchaseInvoiceCommandHandlerTests()
    {
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var header = Account.Create("2000", "Liabilities", AccountType.Liability, isPostingAccount: false);

        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(payable, expense, header);
        _fixture.DbContext.SaveChanges();

        _supplierId = supplier.Id;
        _fiscalPeriodId = fiscalPeriod.Id;
        _payableAccountId = payable.Id;
        _expenseAccountId = expense.Id;
        _headerAccountId = header.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreatePurchaseInvoiceCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private CreatePurchaseInvoiceCommand ValidCommand() => new(
        _supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 15), _payableAccountId, _expenseAccountId, null, "Office supplies", [TestInvoices.PurchaseLine(300m)]);

    [Fact]
    public async Task Handle_ValidCommand_CreatesDraftInvoice()
    {
        var result = await CreateHandler().Handle(ValidCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var invoice = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == result.Value);
        Assert.Equal(PurchaseInvoiceStatus.Draft, invoice.Status);
        Assert.Equal(300m, invoice.Amount);
        Assert.False(string.IsNullOrWhiteSpace(invoice.Number));
    }

    [Fact]
    public async Task Handle_NonExistentSupplier_FailsValidation()
    {
        var command = new CreatePurchaseInvoiceCommand(
            Guid.NewGuid(), _fiscalPeriodId, new DateOnly(2026, 1, 15), _payableAccountId, _expenseAccountId, null, null, [TestInvoices.PurchaseLine(300m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseInvoice.InvalidSupplier", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_HeaderAccountAsPayable_FailsValidation()
    {
        var command = new CreatePurchaseInvoiceCommand(
            _supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 15), _headerAccountId, _expenseAccountId, null, null, [TestInvoices.PurchaseLine(300m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PurchaseInvoice.InvalidAccount", result.FirstError.Code);
    }

    /// <summary>Spec §83: a caller that leaves both accounts unspecified gets them from the
    /// configured "PurchaseInvoicePosted" posting rule instead of failing.</summary>
    [Fact]
    public async Task Handle_AccountsOmitted_ResolvesFromConfiguredPostingRule()
    {
        var rule = PostingRule.Create(PostingRuleEvents.PurchaseInvoicePosted, _expenseAccountId, _payableAccountId, null);
        _fixture.DbContext.PostingRules.Add(rule);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreatePurchaseInvoiceCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 15), null, null, null, null, [TestInvoices.PurchaseLine(300m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var invoice = await _fixture.DbContext.PurchaseInvoices.FirstAsync(i => i.Id == result.Value);
        Assert.Equal(_expenseAccountId, invoice.ExpenseAccountId);
        Assert.Equal(_payableAccountId, invoice.PayableAccountId);
    }

    [Fact]
    public async Task Handle_AccountsOmitted_NoRuleConfigured_FailsClearly()
    {
        var command = new CreatePurchaseInvoiceCommand(_supplierId, _fiscalPeriodId, new DateOnly(2026, 1, 15), null, null, null, null, [TestInvoices.PurchaseLine(300m)]);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PostingRule.NoAccountConfigured", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
