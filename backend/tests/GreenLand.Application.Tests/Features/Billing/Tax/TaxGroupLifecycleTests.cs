using GreenLand.Application.Features.Billing.Tax.Commands.AddTaxGroupMember;
using GreenLand.Application.Features.Billing.Tax.Commands.CreateTaxCode;
using GreenLand.Application.Features.Billing.Tax.Commands.CreateTaxGroup;
using GreenLand.Application.Features.Billing.Tax.Commands.RecordTaxGroupTransaction;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxReconciliation;
using GreenLand.Application.Features.Billing.Tax.Queries.GetTaxSummary;
using GreenLand.Application.Features.Billing.Tax.Queries.ListTaxGroups;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Tax;

/// <summary>Spec §39 Tax Groups/Multiple Taxes/Compound Taxes -- walks a real group (a non-compound
/// federal tax plus a compound local tax) through recording a real transaction, checking the exact
/// compounded arithmetic, that each member posts its own clean two-line Journal Entry (not one shared
/// entry -- see <c>TaxLegRecorder</c>'s own remarks for why), and that Tax Summary/Tax Reconciliation
/// both still read the result correctly with two different tax accounts involved.</summary>
public class TaxGroupLifecycleTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _januaryId;
    private readonly Guid _federalPayableId;
    private readonly Guid _localPayableId;
    private readonly Guid _clearingAccountId;

    public TaxGroupLifecycleTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        var fiscalYear = FiscalYear.Create("FY2026", "Fiscal Year 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var january = FiscalPeriod.Create(fiscalYear.Id, "January", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));
        var federalPayable = Account.Create("2310", "Federal Tax Payable", AccountType.Liability, isPostingAccount: true);
        var localPayable = Account.Create("2320", "Local Tax Payable", AccountType.Liability, isPostingAccount: true);
        var clearing = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true);

        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.FiscalYears.Add(fiscalYear);
        _fixture.DbContext.FiscalPeriods.Add(january);
        _fixture.DbContext.Accounts.AddRange(federalPayable, localPayable, clearing);
        _fixture.DbContext.SaveChanges();

        _januaryId = january.Id;
        _federalPayableId = federalPayable.Id;
        _localPayableId = localPayable.Id;
        _clearingAccountId = clearing.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateTaxCodeCommandHandler CreateTaxCodeHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private CreateTaxGroupCommandHandler CreateGroupHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);
    private AddTaxGroupMemberCommandHandler AddMemberHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);
    private RecordTaxGroupTransactionCommandHandler RecordGroupHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());
    private ListTaxGroupsQueryHandler ListGroupsHandler() => new(_fixture.DbContext);
    private GetTaxSummaryQueryHandler SummaryHandler() => new(_fixture.DbContext);
    private GetTaxReconciliationQueryHandler ReconciliationHandler() => new(_fixture.DbContext);

    [Fact]
    public async Task FullLifecycle_NonCompoundThenCompoundMember_ComputesExactCompoundedTax()
    {
        var federalId = (await CreateTaxCodeHandler().Handle(
            new CreateTaxCodeCommand("FED", "Federal Tax", 10m, new DateOnly(2026, 1, 1), null), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var localId = (await CreateTaxCodeHandler().Handle(
            new CreateTaxCodeCommand("LOCAL", "Local Tax", 5m, new DateOnly(2026, 1, 1), null), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var groupId = (await CreateGroupHandler().Handle(new CreateTaxGroupCommand("COMBO", "Federal + Local"), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        await AddMemberHandler().Handle(new AddTaxGroupMemberCommand(groupId, federalId, IsCompound: false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await AddMemberHandler().Handle(new AddTaxGroupMemberCommand(groupId, localId, IsCompound: true), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var groups = (await ListGroupsHandler().Handle(new ListTaxGroupsQuery(), CancellationToken.None)).Value;
        var group = Assert.Single(groups);
        Assert.Equal(2, group.Members.Count);
        Assert.Equal("FED", group.Members[0].TaxCodeCode);
        Assert.False(group.Members[0].IsCompound);
        Assert.Equal("LOCAL", group.Members[1].TaxCodeCode);
        Assert.True(group.Members[1].IsCompound);

        // Federal: 1000 * 10% = 100 (plain base). Local (compound): (1000 + 100) * 5% = 55.
        var result = await RecordGroupHandler().Handle(
            new RecordTaxGroupTransactionCommand(
                groupId, TaxDirection.Output, new DateOnly(2026, 1, 10), 1000m, _januaryId,
                [new TaxGroupMemberAccount(federalId, _federalPayableId), new TaxGroupMemberAccount(localId, _localPayableId)],
                _clearingAccountId, "Sale to Acme"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);

        var transactions = await _fixture.DbContext.TaxTransactions.AsNoTracking().OrderBy(t => t.TaxCodeId == localId).ToListAsync();
        var federalTransaction = transactions.Single(t => t.TaxCodeId == federalId);
        var localTransaction = transactions.Single(t => t.TaxCodeId == localId);

        Assert.Equal(1000m, federalTransaction.TaxableAmount);
        Assert.Equal(100m, federalTransaction.TaxAmount);
        Assert.Equal(1100m, localTransaction.TaxableAmount); // compounded on 1000 + 100
        Assert.Equal(55m, localTransaction.TaxAmount);

        // Two separate two-line Journal Entries, one per member, not one shared multi-account entry.
        var entries = await _fixture.DbContext.JournalEntries.Include(e => e.Lines).Where(e => e.SourceType == "TaxTransaction").ToListAsync();
        Assert.Equal(2, entries.Count);
        Assert.All(entries, e => Assert.Equal(2, e.Lines.Count));

        var federalEntry = entries.Single(e => e.Id == federalTransaction.JournalEntryId);
        Assert.Equal(100m, federalEntry.Lines.Single(l => l.AccountId == _federalPayableId).CreditAmount);
        Assert.Equal(100m, federalEntry.Lines.Single(l => l.AccountId == _clearingAccountId).DebitAmount);

        var localEntry = entries.Single(e => e.Id == localTransaction.JournalEntryId);
        Assert.Equal(55m, localEntry.Lines.Single(l => l.AccountId == _localPayableId).CreditAmount);
        Assert.Equal(55m, localEntry.Lines.Single(l => l.AccountId == _clearingAccountId).DebitAmount);

        // Tax Summary sums both legs together.
        var summary = (await SummaryHandler().Handle(new GetTaxSummaryQuery(_januaryId), CancellationToken.None)).Value;
        Assert.Equal(155m, summary.TotalOutputTax); // 100 + 55

        // Tax Reconciliation still attributes each leg to its own distinct tax account correctly --
        // proof the "one entry per member" design doesn't corrupt the existing reconciliation query,
        // which assumes exactly two lines per tax transaction's own entry.
        var reconciliation = (await ReconciliationHandler().Handle(new GetTaxReconciliationQuery(), CancellationToken.None)).Value;
        var federalLine = reconciliation.Lines.Single(l => l.AccountId == _federalPayableId);
        var localLine = reconciliation.Lines.Single(l => l.AccountId == _localPayableId);
        // Output tax credits each liability -- a negative debit-normal net, the same convention
        // GetTaxReconciliationQueryHandlerTests's own single-tax-code test already establishes.
        Assert.Equal(-100m, federalLine.SubledgerBalance);
        Assert.Equal(-55m, localLine.SubledgerBalance);
        Assert.Equal(0m, federalLine.Difference);
        Assert.Equal(0m, localLine.Difference);
    }

    [Fact]
    public async Task RecordTaxGroupTransaction_MissingMemberAccount_ReturnsValidationError()
    {
        var federalId = (await CreateTaxCodeHandler().Handle(
            new CreateTaxCodeCommand("FED2", "Federal Tax", 10m, new DateOnly(2026, 1, 1), null), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var groupId = (await CreateGroupHandler().Handle(new CreateTaxGroupCommand("SOLO", "Federal Only"), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        await AddMemberHandler().Handle(new AddTaxGroupMemberCommand(groupId, federalId, IsCompound: false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RecordGroupHandler().Handle(
            new RecordTaxGroupTransactionCommand(groupId, TaxDirection.Output, new DateOnly(2026, 1, 10), 1000m, _januaryId, [], _clearingAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TaxGroupTransaction.MissingMemberAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task RecordTaxGroupTransaction_InactiveGroup_ReturnsValidationError()
    {
        var groupId = (await CreateGroupHandler().Handle(new CreateTaxGroupCommand("RETIRED", "Retired Group"), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var group = await _fixture.DbContext.TaxGroups.FirstAsync(g => g.Id == groupId);
        group.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await RecordGroupHandler().Handle(
            new RecordTaxGroupTransactionCommand(groupId, TaxDirection.Output, new DateOnly(2026, 1, 10), 1000m, _januaryId, [], _clearingAccountId, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TaxGroupTransaction.InvalidGroup", result.FirstError.Code);
    }

    [Fact]
    public async Task AddTaxGroupMember_SameTaxCodeTwice_ReturnsConflict()
    {
        var federalId = (await CreateTaxCodeHandler().Handle(
            new CreateTaxCodeCommand("FED3", "Federal Tax", 10m, new DateOnly(2026, 1, 1), null), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        var groupId = (await CreateGroupHandler().Handle(new CreateTaxGroupCommand("DUPTEST", "Dup Test"), CancellationToken.None)).Value;
        _fixture.DbContext.ChangeTracker.Clear();

        await AddMemberHandler().Handle(new AddTaxGroupMemberCommand(groupId, federalId, IsCompound: false), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await AddMemberHandler().Handle(new AddTaxGroupMemberCommand(groupId, federalId, IsCompound: false), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TaxGroup.DuplicateMember", result.FirstError.Code);
    }

    [Fact]
    public async Task CreateTaxGroup_DuplicateCode_ReturnsConflict()
    {
        var command = new CreateTaxGroupCommand("SAME", "First");
        var first = await CreateGroupHandler().Handle(command, CancellationToken.None);
        Assert.True(first.IsSuccess);

        var second = await CreateGroupHandler().Handle(command with { Name = "Second" }, CancellationToken.None);
        Assert.True(second.IsFailure);
        Assert.Equal("TaxGroup.CodeTaken", second.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
