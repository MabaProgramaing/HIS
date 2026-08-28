using GreenLand.Application.Features.Billing.Salespeople.Commands.AssignSalespersonToSalesInvoice;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Salespeople;

public class AssignSalespersonToSalesInvoiceCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _invoiceId;
    private readonly Guid _salespersonId;
    private readonly Guid _inactiveSalespersonId;

    public AssignSalespersonToSalesInvoiceCommandHandlerTests()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 5000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);
        var invoice = SalesInvoice.Create(
            id => $"INV-{id:N}"[..8], customer.Id, fiscalPeriod.Id, new DateOnly(2026, 1, 15), receivable.Id, revenue.Id, 500m);
        var salesperson = Salesperson.Create("SP1", "Jane Rep", null, 5m);
        var inactiveSalesperson = Salesperson.Create("SP2", "John Rep", null, 5m);
        inactiveSalesperson.Deactivate();

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue);
        _fixture.DbContext.SalesInvoices.Add(invoice);
        _fixture.DbContext.Salespeople.AddRange(salesperson, inactiveSalesperson);
        _fixture.DbContext.SaveChanges();

        _invoiceId = invoice.Id;
        _salespersonId = salesperson.Id;
        _inactiveSalespersonId = inactiveSalesperson.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private AssignSalespersonToSalesInvoiceCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidSalesperson_AssignsIt()
    {
        var result = await CreateHandler().Handle(new AssignSalespersonToSalesInvoiceCommand(_invoiceId, _salespersonId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceId);
        Assert.Equal(_salespersonId, invoice.SalespersonId);
    }

    [Fact]
    public async Task Handle_NullSalespersonId_ClearsAPreviousAssignment()
    {
        await CreateHandler().Handle(new AssignSalespersonToSalesInvoiceCommand(_invoiceId, _salespersonId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new AssignSalespersonToSalesInvoiceCommand(_invoiceId, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var invoice = await _fixture.DbContext.SalesInvoices.FirstAsync(i => i.Id == _invoiceId);
        Assert.Null(invoice.SalespersonId);
    }

    [Fact]
    public async Task Handle_InactiveSalesperson_Fails()
    {
        var result = await CreateHandler().Handle(new AssignSalespersonToSalesInvoiceCommand(_invoiceId, _inactiveSalespersonId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.InvalidSalesperson", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentInvoice_Fails()
    {
        var result = await CreateHandler().Handle(new AssignSalespersonToSalesInvoiceCommand(Guid.NewGuid(), _salespersonId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesInvoice.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
