using GreenLand.Application.Features.Billing.Salespeople.Commands.AssignSalespersonToTerritory;
using GreenLand.Application.Features.Billing.Salespeople.Queries.ListSalespeople;
using GreenLand.Application.Features.Billing.SalesTerritories.Commands.CreateSalesTerritory;
using GreenLand.Application.Features.Billing.SalesTerritories.Commands.SetSalesTerritoryActive;
using GreenLand.Application.Features.Billing.SalesTerritories.Queries.GetTerritoryPerformance;
using GreenLand.Application.Features.Billing.SalesTerritories.Queries.ListSalesTerritories;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.SalesTerritories;

/// <summary>Walks a sales territory from creation through assigning salespeople to it and rolling
/// up their real posted revenue -- the same Posted/PartiallyPaid/Paid revenue rule
/// <c>GetSalespersonPerformanceQueryHandler</c> already uses, summed across every salesperson
/// currently in the territory rather than just one.</summary>
public class SalesTerritoryLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _customerId;
    private readonly Guid _receivableId;
    private readonly Guid _revenueId;

    public SalesTerritoryLifecycleTests()
    {
        var customer = Customer.Create("CUST1", "Acme Corp", null, 50000m, 30);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var receivable = Account.Create("1200", "Accounts Receivable", AccountType.Asset, isPostingAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        _fixture.DbContext.Customers.Add(customer);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(receivable, revenue);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _customerId = customer.Id;
        _receivableId = receivable.Id;
        _revenueId = revenue.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateSalesTerritoryCommandHandler CreateTerritoryHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private SetSalesTerritoryActiveCommandHandler SetActiveHandler() => new(_fixture.UnitOfWork);
    private ListSalesTerritoriesQueryHandler ListTerritoriesHandler() => new(_fixture.DbContext);
    private AssignSalespersonToTerritoryCommandHandler AssignHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private ListSalespeopleQueryHandler ListSalespeopleHandler() => new(_fixture.DbContext);
    private GetTerritoryPerformanceQueryHandler PerformanceHandler() => new(_fixture.DbContext);

    private Guid AddSalesperson(string code, string name)
    {
        var salesperson = Salesperson.Create(code, name, null, 5m);
        _fixture.DbContext.Salespeople.Add(salesperson);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return salesperson.Id;
    }

    private void PostInvoice(Guid salespersonId, decimal amount)
    {
        var invoice = SalesInvoice.Create(id => $"INV-{id:N}", _customerId, _januaryId, new DateOnly(2026, 1, 15), _receivableId, _revenueId, amount);
        invoice.AssignSalesperson(salespersonId);
        invoice.MarkPosted(Guid.NewGuid());
        _fixture.DbContext.SalesInvoices.Add(invoice);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task FullLifecycle_TwoSalespeopleInTerritory_PerformanceSumsBothRevenues()
    {
        var createResult = await CreateTerritoryHandler().Handle(new CreateSalesTerritoryCommand("EAST", "Eastern Region"), CancellationToken.None);
        Assert.True(createResult.IsSuccess);
        var territoryId = createResult.Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var territories = (await ListTerritoriesHandler().Handle(new ListSalesTerritoriesQuery(false), CancellationToken.None)).Value;
        Assert.Single(territories);
        Assert.Equal("EAST", territories[0].Code);

        var sp1 = AddSalesperson("SP1", "Jane Rep");
        var sp2 = AddSalesperson("SP2", "John Rep");
        var spOutside = AddSalesperson("SP3", "Outside Rep");

        Assert.True((await AssignHandler().Handle(new AssignSalespersonToTerritoryCommand(sp1, territoryId), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await AssignHandler().Handle(new AssignSalespersonToTerritoryCommand(sp2, territoryId), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var salespeople = (await ListSalespeopleHandler().Handle(new ListSalespeopleQuery(false), CancellationToken.None)).Value;
        var jane = salespeople.Single(s => s.Id == sp1);
        Assert.Equal(territoryId, jane.SalesTerritoryId);
        Assert.Equal("EAST", jane.SalesTerritoryCode);
        var outsider = salespeople.Single(s => s.Id == spOutside);
        Assert.Null(outsider.SalesTerritoryId);
        Assert.Null(outsider.SalesTerritoryCode);

        PostInvoice(sp1, 500m);
        PostInvoice(sp2, 300m);
        PostInvoice(spOutside, 9000m); // not in the territory -- must not count

        var performance = await PerformanceHandler().Handle(new GetTerritoryPerformanceQuery(territoryId, _januaryId), CancellationToken.None);

        Assert.True(performance.IsSuccess);
        Assert.Equal(2, performance.Value.SalespersonCount);
        Assert.Equal(2, performance.Value.InvoiceCount);
        Assert.Equal(800m, performance.Value.Revenue);
    }

    [Fact]
    public async Task AssignSalespersonToTerritory_Null_ClearsAssignment()
    {
        var territoryId = (await CreateTerritoryHandler().Handle(new CreateSalesTerritoryCommand("EAST", "Eastern Region"), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();
        var sp1 = AddSalesperson("SP1", "Jane Rep");

        Assert.True((await AssignHandler().Handle(new AssignSalespersonToTerritoryCommand(sp1, territoryId), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var cleared = await AssignHandler().Handle(new AssignSalespersonToTerritoryCommand(sp1, null), CancellationToken.None);
        Assert.True(cleared.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var salespeople = (await ListSalespeopleHandler().Handle(new ListSalespeopleQuery(false), CancellationToken.None)).Value;
        Assert.Null(salespeople.Single(s => s.Id == sp1).SalesTerritoryId);
    }

    [Fact]
    public async Task AssignSalespersonToTerritory_InactiveTerritory_ReturnsValidationError()
    {
        var territoryId = (await CreateTerritoryHandler().Handle(new CreateSalesTerritoryCommand("EAST", "Eastern Region"), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.True((await SetActiveHandler().Handle(new SetSalesTerritoryActiveCommand(territoryId, false), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var sp1 = AddSalesperson("SP1", "Jane Rep");

        var result = await AssignHandler().Handle(new AssignSalespersonToTerritoryCommand(sp1, territoryId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Salesperson.InvalidTerritory", result.FirstError.Code);
    }

    [Fact]
    public async Task CreateSalesTerritory_DuplicateCode_ReturnsConflict()
    {
        var command = new CreateSalesTerritoryCommand("EAST", "Eastern Region");
        Assert.True((await CreateTerritoryHandler().Handle(command, CancellationToken.None)).IsSuccess);

        var second = await CreateTerritoryHandler().Handle(command with { Name = "Different Name" }, CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("SalesTerritory.CodeTaken", second.FirstError.Code);
    }

    [Fact]
    public async Task GetTerritoryPerformance_NotFound_ReturnsNotFound()
    {
        var result = await PerformanceHandler().Handle(new GetTerritoryPerformanceQuery(Guid.NewGuid(), _januaryId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("SalesTerritory.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
