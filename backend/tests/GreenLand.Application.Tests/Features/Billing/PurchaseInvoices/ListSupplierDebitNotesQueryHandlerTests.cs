using GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.IssueSupplierDebitNote;
using GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListSupplierDebitNotes;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.PurchaseInvoices;

public class ListSupplierDebitNotesQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _invoiceId;
    private readonly Guid _otherInvoiceId;
    private readonly Guid _fiscalPeriodId;

    public ListSupplierDebitNotesQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var supplier = Supplier.Create("SUP1", "Acme Supplies", null, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var payable = Account.Create("2100", "Accounts Payable", AccountType.Liability, isPostingAccount: true);
        var expense = Account.Create("5000", "Operating Expense", AccountType.Expense, isPostingAccount: true);

        var invoice = PurchaseInvoice.Create(id => $"PINV-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), payable.Id, expense.Id, 300m);
        invoice.MarkPosted(Guid.NewGuid());
        var otherInvoice = PurchaseInvoice.Create(id => $"PINV-{id:N}", supplier.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), payable.Id, expense.Id, 200m);
        otherInvoice.MarkPosted(Guid.NewGuid());

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.BillingSuppliers.Add(supplier);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(payable, expense);
        _fixture.DbContext.PurchaseInvoices.AddRange(invoice, otherInvoice);
        _fixture.DbContext.SaveChanges();

        _invoiceId = invoice.Id;
        _otherInvoiceId = otherInvoice.Id;
        _fiscalPeriodId = fiscalPeriod.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ReturnsOnlyDebitNotesForTheRequestedInvoice()
    {
        var issueHandler = new IssueSupplierDebitNoteCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

        var forThisInvoice = await issueHandler.Handle(
            new IssueSupplierDebitNoteCommand(_invoiceId, 30m, _fiscalPeriodId, new DateOnly(2026, 1, 20), "Damaged goods"), CancellationToken.None);
        Assert.True(forThisInvoice.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var forOtherInvoice = await issueHandler.Handle(
            new IssueSupplierDebitNoteCommand(_otherInvoiceId, 10m, _fiscalPeriodId, new DateOnly(2026, 1, 20), null), CancellationToken.None);
        Assert.True(forOtherInvoice.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new ListSupplierDebitNotesQueryHandler(_fixture.DbContext);
        var result = await handler.Handle(new ListSupplierDebitNotesQuery(_invoiceId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var debitNote = Assert.Single(result.Value);
        Assert.Equal(_invoiceId, debitNote.PurchaseInvoiceId);
        Assert.Equal(30m, debitNote.Amount);
        Assert.Equal(SupplierDebitNoteStatus.Posted, debitNote.Status);
    }

    public void Dispose() => _fixture.Dispose();
}
