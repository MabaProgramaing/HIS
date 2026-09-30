using GreenLand.Application.Features.Reports;
using GreenLand.Application.Tests.TestDoubles;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Shared;

/// <summary>
/// The reports hub (HIS-069): the catalogue is narrowed to what the caller may open, a saved filter
/// is per user and per report, saving the same name again replaces it, and someone else's filter is
/// not found rather than forbidden.
/// </summary>
public class ReportsHubTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };

    [Fact]
    public async Task TheCatalogue_ShowsOnlyWhatTheCallerMayOpen_ByModule()
    {
        _currentUser.GrantedPermissions = ["inventory:items:read", "pharmacy:analytics:read"];

        var inventory = (await new ListReportsQueryHandler(_currentUser).Handle(new ListReportsQuery("inventory"), CancellationToken.None)).Value;

        // Only the item register. Recalls used to be listed here as well, because its descriptor
        // advertised inventory:items:read while the export behind it enforces inventory:recalls:read --
        // so this assertion was pinning the mismatch HIS-227 closed rather than the intended behaviour.
        Assert.Equal(["inventory.items"], inventory.Select(r => r.Key).OrderBy(k => k));

        // And it is listed for somebody holding the code the export actually demands.
        _currentUser.GrantedPermissions = ["inventory:items:read", "inventory:recalls:read"];
        var withRecalls = (await new ListReportsQueryHandler(_currentUser).Handle(new ListReportsQuery("inventory"), CancellationToken.None)).Value;
        Assert.Equal(["inventory.items", "inventory.recalls"], withRecalls.Select(r => r.Key).OrderBy(k => k));

        _currentUser.GrantedPermissions = ["inventory:items:read", "pharmacy:analytics:read"];
        var all = (await new ListReportsQueryHandler(_currentUser).Handle(new ListReportsQuery(), CancellationToken.None)).Value;
        Assert.Contains(all, r => r.Key == "pharmacy.analytics");
        Assert.DoesNotContain(all, r => r.Key == "inventory.stock-valuation");
    }

    [Fact]
    public async Task SavedFilters_ArePerUserAndReport_AndANameSavedAgainReplaces()
    {
        var save = new SaveReportFilterCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser);

        var first = await save.Handle(new SaveReportFilterCommand("inventory.expiring-stock", "Main store, 30 days", "?warehouseId=w1&days=30"), CancellationToken.None);
        Assert.True(first.IsSuccess, first.FirstError.Message);
        Assert.Equal("warehouseId=w1&days=30", first.Value.QueryString);

        var replaced = await save.Handle(new SaveReportFilterCommand("inventory.expiring-stock", "Main store, 30 days", "warehouseId=w1&days=60"), CancellationToken.None);
        Assert.Equal(first.Value.Id, replaced.Value.Id);
        Assert.Equal("warehouseId=w1&days=60", replaced.Value.QueryString);

        await save.Handle(new SaveReportFilterCommand("inventory.items", "Active only", "isActive=true"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var mine = (await new ListMySavedReportFiltersQueryHandler(_fixture.DbContext, _currentUser)
            .Handle(new ListMySavedReportFiltersQuery(), CancellationToken.None)).Value;
        Assert.Equal(2, mine.Count);

        var forExpiring = (await new ListMySavedReportFiltersQueryHandler(_fixture.DbContext, _currentUser)
            .Handle(new ListMySavedReportFiltersQuery("inventory.expiring-stock"), CancellationToken.None)).Value;
        Assert.Single(forExpiring);

        // Another person sees none of them and cannot delete them.
        var other = new FakeCurrentUserService { UserId = Guid.NewGuid() };
        var theirs = (await new ListMySavedReportFiltersQueryHandler(_fixture.DbContext, other)
            .Handle(new ListMySavedReportFiltersQuery(), CancellationToken.None)).Value;
        Assert.Empty(theirs);
        var refused = await new DeleteReportFilterCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, other)
            .Handle(new DeleteReportFilterCommand(first.Value.Id), CancellationToken.None);
        Assert.Equal("SavedReportFilter.NotFound", refused.FirstError.Code);

        var deleted = await new DeleteReportFilterCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser)
            .Handle(new DeleteReportFilterCommand(first.Value.Id), CancellationToken.None);
        Assert.True(deleted.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(1, await _fixture.DbContext.SavedReportFilters.CountAsync());
    }

    [Fact]
    public async Task SavingAFilter_ForAReportTheCallerMayNotOpen_IsNotFound()
    {
        _currentUser.GrantedPermissions = ["inventory:items:read"];
        var result = await new SaveReportFilterCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser)
            .Handle(new SaveReportFilterCommand("inventory.stock-valuation", "x", "a=1"), CancellationToken.None);
        Assert.Equal("Report.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
