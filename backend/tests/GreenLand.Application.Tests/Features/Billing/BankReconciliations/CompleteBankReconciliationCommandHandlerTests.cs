using GreenLand.Application.Features.Billing.BankReconciliations.Commands.CompleteBankReconciliation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.BankReconciliations;

public class CompleteBankReconciliationCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _reconciliationId;

    public CompleteBankReconciliationCommandHandlerTests()
    {
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var bankAccount = BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011", cash.Id);
        var reconciliation = BankReconciliation.Create(bankAccount.Id, new DateOnly(2026, 1, 31), 500m);
        reconciliation.AddStatementLine(new DateOnly(2026, 1, 15), "Deposit", 500m, null);

        _fixture.DbContext.Accounts.Add(cash);
        _fixture.DbContext.BankAccounts.Add(bankAccount);
        _fixture.DbContext.BankReconciliations.Add(reconciliation);
        _fixture.DbContext.SaveChanges();

        _reconciliationId = reconciliation.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CompleteBankReconciliationCommandHandler CreateHandler() => new(_fixture.UnitOfWork);

    [Fact]
    public async Task Handle_InProgressReconciliationWithUnmatchedLine_StillCompletes()
    {
        var result = await CreateHandler().Handle(new CompleteBankReconciliationCommand(_reconciliationId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var reconciliation = await _fixture.DbContext.BankReconciliations.FirstAsync(r => r.Id == _reconciliationId);
        Assert.Equal(BankReconciliationStatus.Completed, reconciliation.Status);
    }

    [Fact]
    public async Task Handle_AlreadyCompletedReconciliation_Fails()
    {
        await CreateHandler().Handle(new CompleteBankReconciliationCommand(_reconciliationId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(new CompleteBankReconciliationCommand(_reconciliationId), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankReconciliation.InvalidTransition", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentReconciliation_Fails()
    {
        var result = await CreateHandler().Handle(new CompleteBankReconciliationCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankReconciliation.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
