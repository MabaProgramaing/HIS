using GreenLand.Application.Features.Billing.JournalEntries.Commands.ApproveJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.SubmitJournalEntryForApproval;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.JournalEntries;

/// <summary>Segregation of duties (spec §58 Maker-Checker): whoever drafted a journal entry may not
/// also approve it, the same rule <c>OverridePurchaseInvoiceMatchCommandHandler</c> already enforces
/// for its own maker-checker pair. The command's own doc comment already claimed this ("so the
/// person approving isn't necessarily the same one who drafted the entry"), but nothing had ever
/// actually enforced it -- the same kind of drift this session has caught and fixed before.</summary>
public class ApproveJournalEntryCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fiscalPeriodId;
    private readonly Guid _accountAId;
    private readonly Guid _accountBId;

    public ApproveJournalEntryCommandHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var fiscalPeriod = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var accountA = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        var accountB = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(fiscalPeriod);
        _fixture.DbContext.Accounts.AddRange(accountA, accountB);
        _fixture.DbContext.SaveChanges();

        _fiscalPeriodId = fiscalPeriod.Id;
        _accountAId = accountA.Id;
        _accountBId = accountB.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateJournalEntryCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider());
    private SubmitJournalEntryForApprovalCommandHandler SubmitHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private ApproveJournalEntryCommandHandler ApproveHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeCurrentUserService());

    private async Task<Guid> CreateAndSubmitAsync()
    {
        var created = await CreateHandler().Handle(
            new CreateJournalEntryCommand(_fiscalPeriodId, new DateOnly(2026, 1, 10), "Test entry",
                [new CreateJournalEntryLineInput(_accountAId, 100m, 0m, "USD", null), new CreateJournalEntryLineInput(_accountBId, 0m, 100m, "USD", null)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await SubmitHandler().Handle(new SubmitJournalEntryForApprovalCommand(created.Value), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        return created.Value;
    }

    private async Task SetCreatorAsync(Guid journalEntryId, string creator)
    {
        var entry = await _fixture.DbContext.JournalEntries.SingleAsync(e => e.Id == journalEntryId);
        entry.CreatedBy = creator;
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task TheCreatorOfAnEntry_CannotApproveIt()
    {
        var entryId = await CreateAndSubmitAsync();
        // Created by the fixture's own user ("test-user"), who is also the one approving.

        var result = await ApproveHandler().Handle(new ApproveJournalEntryCommand(entryId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.ApprovedBySameUser", result.FirstError.Code);
    }

    [Fact]
    public async Task ADifferentPersonFromTheCreator_CanApproveIt()
    {
        var entryId = await CreateAndSubmitAsync();
        await SetCreatorAsync(entryId, "clerk");

        var result = await ApproveHandler().Handle(new ApproveJournalEntryCommand(entryId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.JournalEntries.AsNoTracking().SingleAsync(e => e.Id == entryId);
        Assert.Equal(JournalEntryStatus.Approved, entry.Status);
    }

    [Fact]
    public async Task ASystemPostedEntryWithNoHumanCreator_CanStillBeApproved()
    {
        var entryId = await CreateAndSubmitAsync();
        await SetCreatorAsync(entryId, null!);

        var result = await ApproveHandler().Handle(new ApproveJournalEntryCommand(entryId), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    public void Dispose() => _fixture.Dispose();
}
