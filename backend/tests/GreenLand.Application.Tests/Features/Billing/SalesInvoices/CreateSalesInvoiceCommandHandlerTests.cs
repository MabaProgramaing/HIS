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

    private CreateSalesInvoiceCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());

    private CreateSalesInvoiceCommand ValidCommand() => new(
        _customerId, _fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _revenueAccountId, 500m, "Consulting");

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
            Guid.NewGuid(), _fiscalPeriodId, new DateOnly(2026, 1, 15), _receivableAccountId, _revenueAccountId, 500m, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.InvalidCustomer", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_HeaderAccountAsReceivable_FailsValidation()
    {
        var command = new CreateSalesInvoiceCommand(
            _customerId, _fiscalPeriodId, new DateOnly(2026, 1, 15), _headerAccountId, _revenueAccountId, 500m, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.InvalidAccount", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
