using GreenLand.Application.Features.Billing.JournalEntries.Commands.ApproveJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateSystemJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.PostJournalEntry;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.SubmitJournalEntryForApproval;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.JournalEntries;

/// <summary>
/// The person who drafted a journal entry cannot approve or post it — enforced, not described
/// (HIS-157).
///
/// <para>
/// <b>What was there before.</b> <c>ApproveJournalEntryCommand</c>'s doc comment claimed maker-checker,
/// and a distinct <c>billing:journal-entries:approve</c> permission was the whole of it. The command is
/// <c>(Guid Id)</c>, it carries no approver, and the handler did not even inject
/// <c>ICurrentUserService</c> — <b>nothing compared the drafter to whoever ran it.</b> One person
/// holding both codes could draft, approve and post alone.
/// </para>
///
/// <para>
/// <b>What was checked before narrowing the claim.</b> <c>JournalEntry : AuditableEntity</c>, so the
/// interceptor stamps <c>CreatedBy</c> and <c>UpdatedBy</c> — the approver was always <em>recoverable
/// after the fact</em>. The defect was prevention, not attribution, which is why this adds a refusal
/// rather than an audit event.
/// </para>
///
/// <para>
/// <b>Why a typed id rather than the <c>CreatedBy</c> string that already existed.</b> The interceptor
/// writes <c>currentUser.Username</c>, a mutable display string. A control comparing usernames breaks
/// when someone is renamed, and it breaks <b>open</b> — the drafter would simply be allowed through.
/// <c>PayrollRun.CreatedByUserId</c> made the same choice and this ports it.
/// </para>
/// </summary>
public class JournalEntryMakerCheckerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private static readonly Guid Drafter = Guid.Parse("d0000000-0000-0000-0000-000000000001");
    private static readonly Guid Checker = Guid.Parse("c0000000-0000-0000-0000-000000000002");

    private Guid _periodId;
    private Guid _debitAccountId;
    private Guid _creditAccountId;

    public JournalEntryMakerCheckerTests()
    {
        var year = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        _fixture.DbContext.FiscalYears.Add(year);
        _fixture.DbContext.SaveChanges();

        var period = FiscalPeriod.Create(year.Id, "2026-06", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30));
        _fixture.DbContext.FiscalPeriods.Add(period);
        _periodId = period.Id;

        var debit = Account.Create("5000", "Office Supplies", AccountType.Expense, isPostingAccount: true);
        var credit = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);
        _fixture.DbContext.Accounts.AddRange(debit, credit);
        _debitAccountId = debit.Id;
        _creditAccountId = credit.Id;

        _fixture.DbContext.Currencies.Add(Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    // ---- The refusals ------------------------------------------------------------------------------

    [Fact]
    public async Task TheDrafterCannotApproveTheirOwnEntry()
    {
        var entryId = await DraftAndSubmitAsync(Drafter);

        var result = await Approve(Drafter).Handle(new ApproveJournalEntryCommand(entryId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.CannotApproveOwnEntry", result.FirstError.Code);

        // The refusal has to leave the entry where it was, or a "failed" approval would still have
        // moved it on.
        var entry = await _fixture.DbContext.JournalEntries.AsNoTracking().SingleAsync();
        Assert.Equal(JournalEntryStatus.PendingApproval, entry.Status);
    }

    [Fact]
    public async Task TheDrafterCannotPostTheirOwnEntry_EvenAfterSomeoneElseApprovedIt()
    {
        // PayrollRun guards all three of its decision points, and this is why: an approval obtained by
        // any other route must not leave the drafter free to make the entry real in the ledger.
        var entryId = await DraftAndSubmitAsync(Drafter);

        var approved = await Approve(Checker).Handle(new ApproveJournalEntryCommand(entryId), CancellationToken.None);
        Assert.True(approved.IsSuccess, approved.IsFailure ? approved.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Post(Drafter).Handle(new PostJournalEntryCommand(entryId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("JournalEntry.CannotPostOwnEntry", result.FirstError.Code);
    }

    // ---- Everyone else is unchanged -----------------------------------------------------------------

    [Fact]
    public async Task AnyoneElseApprovesAndPostsExactlyAsBefore()
    {
        var entryId = await DraftAndSubmitAsync(Drafter);

        var approved = await Approve(Checker).Handle(new ApproveJournalEntryCommand(entryId), CancellationToken.None);
        Assert.True(approved.IsSuccess, approved.IsFailure ? approved.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // The approver may post: excluding the drafter does not require a third person.
        var posted = await Post(Checker).Handle(new PostJournalEntryCommand(entryId), CancellationToken.None);
        Assert.True(posted.IsSuccess, posted.IsFailure ? posted.FirstError.Message : null);

        var entry = await _fixture.DbContext.JournalEntries.AsNoTracking().SingleAsync();
        Assert.Equal(JournalEntryStatus.Posted, entry.Status);
    }

    [Fact]
    public async Task AnEntryWithNoRecordedDrafter_IsNotRefused()
    {
        // Every journal entry that existed before this migration has CreatedByUserId NULL. A missing
        // drafter is not evidence that THIS approver drafted it, so the check reads "is not null &&" --
        // ported from PayrollRun, which had the same problem with its own historical rows.
        var entry = JournalEntry.Create(_ => "JE-LEGACY", _periodId, new DateOnly(2026, 6, 15), "Drafted before HIS-157");
        entry.AddLine(JournalEntryLine.Create(_debitAccountId, 10m, 0m, "USD", 1m, 10m, 0m));
        entry.AddLine(JournalEntryLine.Create(_creditAccountId, 0m, 10m, "USD", 1m, 0m, 10m));
        entry.SubmitForApproval();

        _fixture.DbContext.JournalEntries.Add(entry);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Null(entry.CreatedByUserId);

        var result = await Approve(Drafter).Handle(new ApproveJournalEntryCommand(entry.Id), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
    }

    // ---- The field is actually recorded --------------------------------------------------------------

    [Fact]
    public async Task CreatingAnEntry_RecordsWhoDraftedIt()
    {
        // Without this the whole control is inert: a null drafter is never refused, so a create path
        // that forgot to stamp the id would leave every entry approvable by its own author.
        var entryId = await DraftAndSubmitAsync(Drafter);

        var entry = await _fixture.DbContext.JournalEntries.AsNoTracking().SingleAsync(e => e.Id == entryId);

        Assert.Equal(Drafter, entry.CreatedByUserId);
    }

    // ---- Harness -------------------------------------------------------------------------------------

    private ApproveJournalEntryCommandHandler Approve(Guid actor) =>
        new(_fixture.DbContext, _fixture.UnitOfWork, new FakeCurrentUserService { UserId = actor });

    private PostJournalEntryCommandHandler Post(Guid actor) =>
        new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider(),
            new FakeCurrentUserService { UserId = actor });

    private async Task<Guid> DraftAndSubmitAsync(Guid drafter)
    {
        var create = new CreateJournalEntryCommandHandler(
            new CreateSystemJournalEntryCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeDateTimeProvider()),
            new FakeCurrentUserService { UserId = drafter });

        var created = await create.Handle(
            new CreateJournalEntryCommand(
                _periodId, new DateOnly(2026, 6, 15), "Stationery",
                [
                    new CreateJournalEntryLineInput(_debitAccountId, 10m, 0m, "USD", null),
                    new CreateJournalEntryLineInput(_creditAccountId, 0m, 10m, "USD", null),
                ]),
            CancellationToken.None);

        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var submitted = await new SubmitJournalEntryForApprovalCommandHandler(_fixture.DbContext, _fixture.UnitOfWork)
            .Handle(new SubmitJournalEntryForApprovalCommand(created.Value), CancellationToken.None);

        Assert.True(submitted.IsSuccess, submitted.IsFailure ? submitted.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return created.Value;
    }

    public void Dispose() => _fixture.Dispose();
}
