using GreenLand.Application.Features.Billing.PettyCash.Commands.RecordPettyCashExpense;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.PettyCash;

public class RecordPettyCashExpenseCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _fundId;
    private readonly Guid _expenseAccountId;

    public RecordPettyCashExpenseCommandHandlerTests()
    {
        var pettyCash = Account.Create("1050", "Petty Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var officeSupplies = Account.Create("6000", "Office Supplies Expense", AccountType.Expense, isPostingAccount: true);
        var fund = PettyCashFund.Create("PCF1", "Front Desk Fund", "Jane Doe", pettyCash.Id, 500m);

        _fixture.DbContext.Accounts.AddRange(pettyCash, officeSupplies);
        _fixture.DbContext.PettyCashFunds.Add(fund);
        _fixture.DbContext.SaveChanges();

        _fundId = fund.Id;
        _expenseAccountId = officeSupplies.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private RecordPettyCashExpenseCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new FakeDateTimeProvider());

    [Fact]
    public async Task Handle_ValidExpense_RecordsVoucherWithNoJournalEntry()
    {
        var command = new RecordPettyCashExpenseCommand(_fundId, new DateOnly(2026, 1, 5), 30m, _expenseAccountId, "Paper");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var transaction = await _fixture.DbContext.PettyCashTransactions.FirstAsync(t => t.Id == result.Value);
        Assert.Equal(PettyCashTransactionType.Expense, transaction.Type);
        Assert.Equal(_expenseAccountId, transaction.ExpenseAccountId);
        Assert.Null(transaction.JournalEntryId);
        Assert.Null(transaction.ReplenishmentTransactionId);
        Assert.Equal(0, await _fixture.DbContext.JournalEntries.CountAsync());
    }

    [Fact]
    public async Task Handle_InactiveFund_Fails()
    {
        var fund = await _fixture.DbContext.PettyCashFunds.FirstAsync(f => f.Id == _fundId);
        fund.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new RecordPettyCashExpenseCommand(_fundId, new DateOnly(2026, 1, 5), 30m, _expenseAccountId, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PettyCashExpense.InactiveFund", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentExpenseAccount_Fails()
    {
        var command = new RecordPettyCashExpenseCommand(_fundId, new DateOnly(2026, 1, 5), 30m, Guid.NewGuid(), null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PettyCashExpense.InvalidExpenseAccount", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
