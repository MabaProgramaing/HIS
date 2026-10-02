using GreenLand.Application.Features.Billing.Rounding;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Rounding;

/// <summary>Spec §94: the configured rules reach invoice pricing and the tax transactions posted for it.</summary>
public class RoundingPolicyHandlerTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 3, 2);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _customerId;
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _vatId;

    public RoundingPolicyHandlerTests()
    {
        var db = _fixture.DbContext;
        var customer = Customer.Create("CUST1", "Acme Clinics", null, 0m, 30);
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var period = FiscalPeriod.Create(year.Id, "March", new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var vatPayable = Account.Create("2300", "VAT Payable", AccountType.Liability, isPostingAccount: true);
        var vat = TaxCode.Create("VAT15", "Standard VAT", 15m, new DateOnly(2026, 1, 1), null);

        db.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));
        db.Customers.Add(customer);
        db.FiscalYears.Add(year);
        db.FiscalPeriods.Add(period);
        db.Accounts.AddRange(receivable, revenue, vatPayable);
        db.TaxCodes.Add(vat);
        db.PostingRules.Add(PostingRule.Create(PostingRuleEvents.SalesInvoicePosted, receivable.Id, revenue.Id, vatPayable.Id));
        db.SaveChanges();
        db.ChangeTracker.Clear();

        _customerId = customer.Id;
        _fiscalPeriodId = period.Id;
        _vatId = vat.Id;
    }

    public void Dispose() => _fixture.Dispose();

    private async Task<SalesInvoice> PostedInvoiceAsync()
    {
        var created = await new CreateSalesInvoiceCommandHandler(_fixture.UnitOfWork, _fixture.DbContext).Handle(
            new CreateSalesInvoiceCommand(_customerId, _fiscalPeriodId, Day, null, null, null, null,
                [new SalesInvoiceLineInput(null, "Consult", 3m, 10.335m, null, 0m, null, _vatId, null)]),
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var posted = await new PostSalesInvoiceCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider(), new FakeCurrentUserService())
            .Handle(new PostSalesInvoiceCommand(created.Value), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return await _fixture.DbContext.SalesInvoices.AsNoTracking().Include(i => i.Lines).FirstAsync(i => i.Id == created.Value);
    }

    [Fact]
    public async Task NoPolicy_KeepsTheFourDecimalDefaults()
    {
        var policy = await new GetRoundingPolicyQueryHandler(_fixture.DbContext).Handle(new GetRoundingPolicyQuery(), CancellationToken.None);
        Assert.False(policy.Value.IsConfigured);

        var invoice = await PostedInvoiceAsync();

        Assert.Equal(31.005m, invoice.Subtotal);
        Assert.Equal(4.6508m, invoice.TaxTotal); // 4.65075, half to even
    }

    [Fact]
    public async Task ConfiguredPolicy_PricesAndTaxesTheInvoiceAndItsTaxTransactions()
    {
        var set = await new SetRoundingPolicyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork).Handle(
            new SetRoundingPolicyCommand(
                new RoundingRuleDto(2, RoundingMethod.HalfAwayFromZero), new RoundingRuleDto(2, RoundingMethod.HalfAwayFromZero),
                new RoundingRuleDto(2, RoundingMethod.HalfAwayFromZero), new RoundingRuleDto(2, RoundingMethod.HalfAwayFromZero),
                new RoundingRuleDto(6, RoundingMethod.HalfEven), RoundingMethod.HalfAwayFromZero),
            CancellationToken.None);
        Assert.True(set.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var invoice = await PostedInvoiceAsync();

        Assert.Equal(31.01m, invoice.Subtotal);
        Assert.Equal(4.65m, invoice.TaxTotal); // 4.6515
        var recorded = (await _fixture.DbContext.TaxTransactions.AsNoTracking().Select(t => t.TaxAmount).ToListAsync()).Sum();
        Assert.Equal(invoice.TaxTotal, recorded);
    }
}
