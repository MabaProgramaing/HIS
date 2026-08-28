using GreenLand.Application.Features.Billing.BankReconciliations.Commands.CreateBankReconciliation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.BankReconciliations;

public class CreateBankReconciliationCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _bankAccountId;

    public CreateBankReconciliationCommandHandlerTests()
    {
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var bankAccount = BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011", cash.Id);

        _fixture.DbContext.Accounts.Add(cash);
        _fixture.DbContext.BankAccounts.Add(bankAccount);
        _fixture.DbContext.SaveChanges();

        _bankAccountId = bankAccount.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateBankReconciliationCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesInProgressReconciliation()
    {
        var command = new CreateBankReconciliationCommand(_bankAccountId, new DateOnly(2026, 1, 31), 5000m);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var reconciliation = await _fixture.DbContext.BankReconciliations.FirstAsync(r => r.Id == result.Value);
        Assert.Equal(_bankAccountId, reconciliation.BankAccountId);
        Assert.Equal(BankReconciliationStatus.InProgress, reconciliation.Status);
        Assert.Equal(5000m, reconciliation.StatementEndingBalance);
    }

    [Fact]
    public async Task Handle_NonExistentBankAccount_Fails()
    {
        var command = new CreateBankReconciliationCommand(Guid.NewGuid(), new DateOnly(2026, 1, 31), 5000m);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankReconciliation.InvalidBankAccount", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
