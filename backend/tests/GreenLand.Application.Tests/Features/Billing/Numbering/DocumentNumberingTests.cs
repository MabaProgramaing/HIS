using GreenLand.Application.Features.Billing.Numbering.Commands.CreateNumberingSequence;
using GreenLand.Application.Features.Billing.Numbering.Queries.ListNumberingSequences;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Numbering;

/// <summary>Proves spec §65-67's real sequential numbering end to end -- INV-2026-000001,
/// INV-2026-000002, ... -- replacing the id-suffix string every invoice-creating handler used
/// before this, and the two properties that actually matter: a fiscal year resets the count (§67),
/// and a document that fails validation after its number was resolved never actually consumes it
/// (§67's own "gaps policy"), since nothing was ever saved.</summary>
public class DocumentNumberingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _customerId;
    private readonly Guid _fiscalYear2026Id;
    private readonly Guid _fiscalPeriod2026Id;
    private readonly Guid _fiscalYear2027Id;
    private readonly Guid _fiscalPeriod2027Id;
    private readonly Guid _receivableAccountId;
    private readonly Guid _revenueAccountId;

    public DocumentNumberingTests()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear2026 = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod2026 = FiscalPeriod.Create(fiscalYear2026.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var fiscalYear2027 = FiscalYear.Create("FY2027", "Fiscal Year 2027", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31));
        var fiscalPeriod2027 = FiscalPeriod.Create(fiscalYear2027.Id, "January", new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.AddRange(fiscalYear2026, fiscalYear2027);
        _fixture.DbContext.FiscalPeriods.AddRange(fiscalPeriod2026, fiscalPeriod2027);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue);
        _fixture.DbContext.SaveChanges();

        _customerId = customer.Id;
        _fiscalYear2026Id = fiscalYear2026.Id;
        _fiscalPeriod2026Id = fiscalPeriod2026.Id;
        _fiscalYear2027Id = fiscalYear2027.Id;
        _fiscalPeriod2027Id = fiscalPeriod2027.Id;
        _receivableAccountId = receivable.Id;
        _revenueAccountId = revenue.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateSalesInvoiceCommandHandler InvoiceHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private CreateNumberingSequenceCommandHandler SequenceHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private ListNumberingSequencesQueryHandler ListHandler() => new(_fixture.DbContext);

    private CreateSalesInvoiceCommand Command(Guid fiscalPeriodId, decimal amount = 500m) =>
        new(_customerId, fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _revenueAccountId, null, "Consulting", [TestInvoices.SalesLine(amount)]);

    [Fact]
    public async Task TwoInvoicesInTheSameFiscalYear_GetRealSequentialNumbers()
    {
        var first = await InvoiceHandler().Handle(Command(_fiscalPeriod2026Id), CancellationToken.None);
        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await InvoiceHandler().Handle(Command(_fiscalPeriod2026Id), CancellationToken.None);
        Assert.True(second.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var firstInvoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == first.Value);
        var secondInvoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == second.Value);

        Assert.Equal("INV-2026-000001", firstInvoice.Number);
        Assert.Equal("INV-2026-000002", secondInvoice.Number);
    }

    [Fact]
    public async Task ADifferentFiscalYear_StartsItsOwnCountAtOne()
    {
        var year1Invoice = await InvoiceHandler().Handle(Command(_fiscalPeriod2026Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();
        var year1Second = await InvoiceHandler().Handle(Command(_fiscalPeriod2026Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var year2Invoice = await InvoiceHandler().Handle(Command(_fiscalPeriod2027Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var year2Entity = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == year2Invoice.Value);

        Assert.Equal("INV-2027-000001", year2Entity.Number); // not 000003 -- 2027 has never been used before.
    }

    [Fact]
    public async Task AnInvoiceThatFailsValidationAfterItsNumberWasResolved_NeverActuallyConsumesIt()
    {
        // A zero-priced line bypasses the validator here (the handler is called directly) and fails
        // inside SalesInvoice.SetLines, after the number has already been resolved (but not yet persisted).
        var failed = await InvoiceHandler().Handle(Command(_fiscalPeriod2026Id, amount: 0m), CancellationToken.None);
        Assert.True(failed.IsFailure);
        _fixture.DbContext.ChangeTracker.Clear();

        var succeeded = await InvoiceHandler().Handle(Command(_fiscalPeriod2026Id), CancellationToken.None);
        Assert.True(succeeded.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == succeeded.Value);

        Assert.Equal("INV-2026-000001", invoice.Number); // still 000001 -- the failed attempt left no gap.
    }

    [Fact]
    public async Task APreConfiguredSequence_OverridesTheDefaultPrefixAndPadding()
    {
        var created = await SequenceHandler().Handle(
            new CreateNumberingSequenceCommand(NumberingDocumentType.SalesInvoice, _fiscalYear2026Id, "SI", 4, 100), CancellationToken.None);
        Assert.True(created.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await InvoiceHandler().Handle(Command(_fiscalPeriod2026Id), CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var invoice = await _fixture.DbContext.SalesInvoices.AsNoTracking().SingleAsync(i => i.Id == result.Value);

        Assert.Equal("SI-2026-0100", invoice.Number);
    }

    [Fact]
    public async Task CreatingASequenceTwiceForTheSameDocumentTypeAndYear_IsRejected()
    {
        await SequenceHandler().Handle(new CreateNumberingSequenceCommand(NumberingDocumentType.SalesInvoice, _fiscalYear2026Id, "SI", 4, 1), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var duplicate = await SequenceHandler().Handle(
            new CreateNumberingSequenceCommand(NumberingDocumentType.SalesInvoice, _fiscalYear2026Id, "SI2", 4, 1), CancellationToken.None);

        Assert.True(duplicate.IsFailure);
        Assert.Equal("NumberingSequence.AlreadyExists", duplicate.FirstError.Code);
    }

    [Fact]
    public async Task ListingSequences_ReflectsTheNextValueAfterUse()
    {
        await InvoiceHandler().Handle(Command(_fiscalPeriod2026Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var list = await ListHandler().Handle(new ListNumberingSequencesQuery(), CancellationToken.None);

        Assert.True(list.IsSuccess);
        var sequence = Assert.Single(list.Value);
        Assert.Equal(NumberingDocumentType.SalesInvoice, sequence.DocumentType);
        Assert.Equal(2, sequence.NextValue); // one consumed already, so the next call gets 2.
    }

    public void Dispose() => _fixture.Dispose();
}
