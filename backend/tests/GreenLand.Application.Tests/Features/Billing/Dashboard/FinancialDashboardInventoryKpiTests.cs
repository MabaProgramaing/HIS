using GreenLand.Application.Features.Billing.Dashboard;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Dashboard;

/// <summary>The inventory-KPI composition half of <see cref="FinancialDashboardTests"/>, split into its own
/// Postgres-backed class: <c>GetInventoryKpisQueryHandler</c>'s own <c>DateTimeOffset</c> range query does not
/// translate under the lightweight SQLite fixture the rest of the dashboard's tests use (see
/// <see cref="PostgresFixture"/>'s own doc comment) -- the same reason Inventory's own KPI tests use it.</summary>
public class FinancialDashboardInventoryKpiTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly FakeCurrentUserService _user = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 3, 31, 12, 0, 0, TimeSpan.Zero));

    public Task InitializeAsync()
    {
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var march = FiscalPeriod.Create(year.Id, "March", new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 31));
        _fixture.DbContext.FiscalYears.Add(year);
        _fixture.DbContext.FiscalPeriods.Add(march);
        return _fixture.DbContext.SaveChangesAsync();
    }

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();

    private Task<GreenLand.Application.Common.Models.Result<FinancialDashboardDto>> DashboardAsync() =>
        new GetFinancialDashboardQueryHandler(_fixture.DbContext, _clock, _user)
            .Handle(new GetFinancialDashboardQuery(new DateOnly(2026, 3, 31)), CancellationToken.None);

    [RequiresPostgresFact]
    public async Task InventoryKpis_PresentWhenTheCallerHoldsInventoryAnalyticsRead()
    {
        _user.GrantedPermissions = ["billing:dashboard:read", "inventory:analytics:read"];

        var result = await DashboardAsync();

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.InventoryKpis);
    }

    [RequiresPostgresFact]
    public async Task InventoryKpis_NullWithoutThePermission()
    {
        _user.GrantedPermissions = ["billing:dashboard:read"];

        var result = await DashboardAsync();

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.InventoryKpis);
    }
}
