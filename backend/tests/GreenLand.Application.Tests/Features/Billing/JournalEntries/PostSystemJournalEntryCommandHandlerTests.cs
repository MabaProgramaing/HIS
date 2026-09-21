using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.PostSystemJournalEntry;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.JournalEntries;

/// <summary>
/// A journal entry produced by the system because a business event demanded it. The two properties
/// that matter, and that the inventory bridge had neither of: it must actually be Posted (reports count
/// Posted entries only, so a Draft is silently absent from the ledger), and it must not depend on the
/// billing rights of whoever's request happened to trigger it.
/// </summary>
public class PostSystemJournalEntryCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _debitAccountId;
    private readonly Guid _creditAccountId;
    private readonly FiscalPeriod _period;

    public PostSystemJournalEntryCommandHandlerTests()
    {
        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));

        var debit = Account.Create("1300", "Inventory", AccountType.Asset, isPostingAccount: true);
        var credit = Account.Create("2110", "Goods received not invoiced", AccountType.Liability, isPostingAccount: true);
        _fixture.DbContext.Accounts.AddRange(debit, credit);

        var year = FiscalYear.Create("FY2026", "2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        _fixture.DbContext.FiscalYears.Add(year);

        _period = FiscalPeriod.Create(year.Id, "2026-09", new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30));
        _fixture.DbContext.FiscalPeriods.Add(_period);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _debitAccountId = debit.Id;
        _creditAccountId = credit.Id;
    }

    private PostSystemJournalEntryCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());

    private PostSystemJournalEntryCommand Command(Guid? sourceId = null) => new(
        _period.Id, new DateOnly(2026, 9, 15), "Inventory received: item X", "InventoryCostEvent", sourceId ?? Guid.NewGuid(),
        [
            new CreateJournalEntryLineInput(_debitAccountId, 25m, 0m, "USD", "Inventory received"),
            new CreateJournalEntryLineInput(_creditAccountId, 0m, 25m, "USD", "Inventory received"),
        ]);

    [Fact]
    public async Task Handle_PostsTheEntryStraightAway_SoItReachesTheLedger()
    {
        var sourceId = Guid.NewGuid();

        var result = await CreateHandler().Handle(Command(sourceId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();
        var entry = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).SingleAsync(e => e.Id == result.Value);

        Assert.Equal(JournalEntryStatus.Posted, entry.Status);
        Assert.NotNull(entry.PostedAt);
        Assert.Equal(25m, entry.Lines.Sum(l => l.BaseCurrencyDebitAmount));
        Assert.Equal(25m, entry.Lines.Sum(l => l.BaseCurrencyCreditAmount));
    }

    /// <summary>Spec §87: a ledger entry must be traceable back to what produced it.</summary>
    [Fact]
    public async Task Handle_RecordsWhatProducedTheEntry()
    {
        var sourceId = Guid.NewGuid();

        var result = await CreateHandler().Handle(Command(sourceId), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
        var entry = await _fixture.DbContext.JournalEntries.SingleAsync(e => e.Id == result.Value);

        Assert.Equal("InventoryCostEvent", entry.SourceType);
        Assert.Equal(sourceId, entry.SourceId);
    }

    [Fact]
    public async Task Handle_ClosedPeriod_IsRefusedAndNothingIsSaved()
    {
        var period = await _fixture.DbContext.FiscalPeriods.SingleAsync(p => p.Id == _period.Id);
        period.SoftClose();
        period.Close();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.PeriodClosed", result.FirstError.Code);
        Assert.Empty(await _fixture.DbContext.JournalEntries.ToListAsync());
    }

    /// <summary>The builder's validation is shared, so a bad account is refused here exactly as it is by hand.</summary>
    [Fact]
    public async Task Handle_UnknownCurrency_IsRefused()
    {
        var command = Command() with
        {
            Lines =
            [
                new CreateJournalEntryLineInput(_debitAccountId, 25m, 0m, "XXX", null),
                new CreateJournalEntryLineInput(_creditAccountId, 0m, 25m, "XXX", null),
            ],
        };

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.InvalidCurrency", result.FirstError.Code);
    }

    /// <summary>
    /// The storekeeper who receives the goods holds no billing rights. The hand-keyed command is
    /// refused for them; the system command must not be, or the posting fails exactly when it is needed.
    /// </summary>
    [Fact]
    public async Task ACallerWithNoBillingRights_CannotKeyAnEntry_ButTheSystemCommandIsNotBlocked()
    {
        var storekeeper = new FakeCurrentUserService { GrantedPermissions = [] };

        var handKeyed = new AuthorizationBehavior<CreateJournalEntryCommand, Result<Guid>>(storekeeper);
        var handKeyedRan = false;

        var refused = await handKeyed.Handle(
            new CreateJournalEntryCommand(_period.Id, new DateOnly(2026, 9, 15), null, []),
            _ => { handKeyedRan = true; return Task.FromResult(Result.Success(Guid.NewGuid())); },
            CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.False(handKeyedRan);

        var system = new AuthorizationBehavior<PostSystemJournalEntryCommand, Result<Guid>>(storekeeper);
        var systemRan = false;

        var allowed = await system.Handle(
            Command(), _ => { systemRan = true; return Task.FromResult(Result.Success(Guid.NewGuid())); },
            CancellationToken.None);

        Assert.True(allowed.IsSuccess);
        Assert.True(systemRan);
    }

    [Fact]
    public void TheSystemCommand_IsNotClientFacing()
    {
        Assert.False(typeof(IRequirePermission).IsAssignableFrom(typeof(PostSystemJournalEntryCommand)));
    }

    public void Dispose() => _fixture.Dispose();
}
