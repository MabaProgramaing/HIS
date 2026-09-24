using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Billing.InventoryPosting;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Billing.InventoryPosting;

/// <summary>
/// Whether a costed movement is <b>allowed</b> to reach the ledger — the question the rest of this folder
/// could not ask (HIS-182).
///
/// <para>
/// <b>Why none of the existing tests caught it.</b> <c>InventoryCostToJournalHandlerTests</c> passes a
/// <see cref="RecordingSender"/>, a double that captures the command and returns success <b>without running
/// the MediatR pipeline</b>. The refusal happens in <c>AuthorizationBehavior</c>, which that double
/// replaces. So every test in the file was green while, in production, the bridge sent a command gated on
/// <c>billing:journal-entries:write</c> as whoever moved the stock — and <b>no seeded role holds a single
/// <c>billing:</c> permission</b>. A test that bypasses the behaviour that refuses the call is the reason
/// this shipped, and it is the reason these tests build the real pipeline instead.
/// </para>
/// </summary>
public sealed class InventoryCostToJournalAuthorizationTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly ServiceProvider _provider;

    private readonly Guid _assetAccountId;
    private readonly Guid _grniAccountId;
    private readonly Guid _itemId = Guid.NewGuid();
    private readonly Guid _warehouseId = Guid.NewGuid();
    private readonly Guid _periodId;

    public InventoryCostToJournalAuthorizationTests()
    {
        var asset = Account.Create("1300", "Inventory", AccountType.Asset, isPostingAccount: true);
        var grni = Account.Create("2110", "Goods received not invoiced", AccountType.Liability, isPostingAccount: true);
        _fixture.DbContext.Accounts.AddRange(asset, grni);
        _assetAccountId = asset.Id;
        _grniAccountId = grni.Id;

        var year = FiscalYear.Create("FY2026", "2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        _fixture.DbContext.FiscalYears.Add(year);

        var period = FiscalPeriod.Create(year.Id, "2026-09", new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30));
        _fixture.DbContext.FiscalPeriods.Add(period);
        _periodId = period.Id;

        _fixture.DbContext.Currencies.Add(Currency.Create("JOD", "Jordanian Dinar", "JD", 3, isBaseCurrency: true));

        _fixture.DbContext.InventoryPostingAccountMaps.AddRange(
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.InventoryAsset, _assetAccountId),
            InventoryPostingAccountMap.Create(InventoryPostingPurpose.GoodsReceivedNotInvoiced, _grniAccountId));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        // The real pipeline, with the behaviour that does the refusing. TransactionBehavior is registered
        // first for the same reason production registers it first.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IUnitOfWork>(_fixture.UnitOfWork);
        services.AddSingleton<IApplicationDbContext>(_fixture.DbContext);
        services.AddSingleton<IDateTimeProvider>(new FakeDateTimeProvider());
        services.AddSingleton<ICurrentUserService>(_currentUser);
        services.AddSingleton(typeof(Microsoft.Extensions.Logging.ILogger<>), typeof(NullLogger<>));
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(CreateJournalEntryCommand).Assembly);
            cfg.AddOpenBehavior(typeof(TransactionBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuthorizationBehavior<,>));
        });

        _provider = services.BuildServiceProvider();
    }

    /// <summary>
    /// A storekeeper as <c>IdentitySeeder</c> actually grants one: <c>module:inventory</c> and inventory
    /// codes, and <b>nothing from billing</b>. Using an admin-shaped principal here — the fake's default,
    /// which holds every permission — is precisely what hides this defect.
    /// </summary>
    private void SignInAsStorekeeper()
    {
        _currentUser.UserId = Guid.NewGuid();
        _currentUser.IsAuthenticated = true;
        _currentUser.GrantedPermissions =
        [
            "module:inventory",
            "inventory:dashboard:read",
            "inventory:items:read",
            "inventory:ledger:write",
            "inventory:goods-receipts:write",
        ];
    }

    /// <summary>
    /// What the outbox dispatcher looks like: a <c>BackgroundService</c> resolving its own scope, with no
    /// <c>HttpContext</c> at all. <c>CurrentUserService.IsAuthenticated</c> reads
    /// <c>HttpContext?.User?.Identity?.IsAuthenticated ?? false</c>, so this is the honest shape.
    /// </summary>
    private void RunAsTheBackgroundDispatcher()
    {
        _currentUser.UserId = null;
        _currentUser.IsAuthenticated = false;
        _currentUser.GrantedPermissions = [];
    }

    private InventoryCostToJournalHandler Bridge() =>
        new(_fixture.DbContext,
            _provider.GetRequiredService<ISender>(),
            new GreenLand.Persistence.Integration.InboxGuard(_fixture.DbContext, new FakeDateTimeProvider()),
            NullLogger<InventoryCostToJournalHandler>.Instance);

    private static IntegrationEventNotification CostEvent(Guid itemId, Guid warehouseId) =>
        new(new IntegrationEvent(
            Guid.NewGuid(),
            InventoryEventTypes.InventoryCostPosted,
            SchemaVersion: 1,
            OccurredAt: new DateTimeOffset(2026, 9, 15, 10, 0, 0, TimeSpan.Zero),
            AggregateType: "Item",
            AggregateId: itemId,
            CorrelationId: Guid.NewGuid(),
            Payload: new Dictionary<string, string>
            {
                ["warehouseId"] = warehouseId.ToString(),
                ["quantity"] = "10",
                ["unitCost"] = "2.5",
                ["resultingAverageUnitCost"] = "2.5",
                ["currencyCode"] = "JOD",
                ["direction"] = nameof(InventoryCostDirection.Received),
            }));

    private async Task<JournalEntry?> PostedEntryAsync()
    {
        _fixture.DbContext.ChangeTracker.Clear();

        return await _fixture.DbContext.JournalEntries.AsNoTracking()
            .Include(e => e.Lines)
            .FirstOrDefaultAsync(e => e.SourceType == InventoryPostingSource.SourceType);
    }

    [Fact]
    public async Task AStorekeepersCostedMovement_ReachesTheLedger_ThoughTheyHoldNoBillingPermission()
    {
        SignInAsStorekeeper();

        Assert.False(_currentUser.HasPermission("billing:journal-entries:write"));

        await Bridge().Handle(CostEvent(_itemId, _warehouseId), CancellationToken.None);

        var entry = await PostedEntryAsync();

        Assert.NotNull(entry);
        Assert.Equal(_periodId, entry.FiscalPeriodId);
        Assert.Equal(2, entry.Lines.Count);
        Assert.Equal(25m, entry.Lines.Sum(l => l.DebitAmount));

        // Nobody drafted it, and that is the point: recording the storekeeper as the maker would leave
        // maker-checker comparing an approver against a person who never made a decision.
        Assert.Null(entry.CreatedByUserId);
    }

    [Fact]
    public async Task ARedrivenMessage_Posts_EvenThoughTheDispatcherHasNoHttpContextAtAll()
    {
        // The assertion nothing could make before this task. MarkForRedelivery sets the outbox row back to
        // Pending and the dispatcher runs it again -- as a BackgroundService, where IsAuthenticated is
        // false. Every retry used to fail Auth.Unauthenticated, for every message and every user, so the
        // recovery path built by HIS-155/156 could never once have succeeded.
        RunAsTheBackgroundDispatcher();

        await Bridge().Handle(CostEvent(_itemId, _warehouseId), CancellationToken.None);

        var entry = await PostedEntryAsync();

        Assert.NotNull(entry);
        Assert.Equal(25m, entry.Lines.Sum(l => l.DebitAmount));
    }

    [Fact]
    public async Task TheHumanEndpointIsStillGated_SoThisDidNotOpenTheLedgerToTheWarehouse()
    {
        // The other half of the fix, and the reason it is two commands rather than one with the permission
        // removed: a storekeeper writing a journal entry BY HAND is exactly the maker-checker separation
        // HIS-157 built, and it still refuses.
        SignInAsStorekeeper();

        var result = await _provider.GetRequiredService<ISender>().Send(
            new CreateJournalEntryCommand(
                _periodId,
                new DateOnly(2026, 9, 15),
                "Hand-written by a storekeeper",
                [
                    new CreateJournalEntryLineInput(_assetAccountId, 25m, 0m, "JOD", null),
                    new CreateJournalEntryLineInput(_grniAccountId, 0m, 25m, "JOD", null),
                ]));

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.Forbidden", result.FirstError.Code);

        Assert.Null(await PostedEntryAsync());
    }

    [Fact]
    public async Task AnAdministratorSeesTheSameOutcome_WhichIsWhyAnAdminPrincipalHidThis()
    {
        // The fake's default caller holds every permission, so this passed before the fix as well. It is
        // here as the control: same event, same assertions, different principal -- and only the
        // storekeeper-shaped one above could tell the two worlds apart.
        _currentUser.UserId = Guid.NewGuid();
        _currentUser.IsAuthenticated = true;
        _currentUser.GrantedPermissions = null;

        await Bridge().Handle(CostEvent(_itemId, _warehouseId), CancellationToken.None);

        Assert.NotNull(await PostedEntryAsync());
    }

    public void Dispose()
    {
        _provider.Dispose();
        _fixture.Dispose();
    }
}
