using GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListPurchaseInvoices;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.PurchaseInvoices;

public class ListPurchaseInvoicesQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public ListPurchaseInvoicesQueryHandlerTests()
    {
        var supplierA = Supplier.Create("SUPA", "Acme Supplies", null, 30);
        var supplierB = Supplier.Create("SUPB", "Beta Traders", null, 30);
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        // Full GUID as the number suffix -- Version 7 GUIDs are time-ordered, so their *first* hex
        // chars (not last) collide when two are created within the same millisecond, which the AR
        // equivalent of this test hit with a naive [..8] slice. Avoided here from the start.
        var earlierInvoice = PurchaseInvoice.Create(
            id => $"PINV-{id:N}", supplierA.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 5), payable.Id, expense.Id, 100m);
        var laterInvoice = PurchaseInvoice.Create(
            id => $"PINV-{id:N}", supplierB.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 20), payable.Id, expense.Id, 200m);

        _fixture.DbContext.BillingSuppliers.AddRange(supplierA, supplierB);
        _fixture.DbContext.Accounts.AddRange(payable, expense);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.PurchaseInvoices.AddRange(earlierInvoice, laterInvoice);
        _fixture.DbContext.SaveChanges();

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private ListPurchaseInvoicesQueryHandler CreateHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task Handle_ReturnsInvoicesNewestFirstWithSupplierNames()
    {
        var result = await CreateHandler().Handle(new ListPurchaseInvoicesQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal("SUPB", result.Value[0].SupplierCode);
        Assert.Equal("Beta Traders", result.Value[0].SupplierName);
        Assert.Equal("SUPA", result.Value[1].SupplierCode);
    }

    public void Dispose() => _fixture.Dispose();
}
