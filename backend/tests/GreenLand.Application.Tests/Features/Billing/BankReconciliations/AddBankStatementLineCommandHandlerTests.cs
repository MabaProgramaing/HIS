using GreenLand.Application.Features.Billing.BankReconciliations.Commands.AddBankStatementLine;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.BankReconciliations;

public class AddBankStatementLineCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _reconciliationId;

    public AddBankStatementLineCommandHandlerTests()
    {
        var cash = Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var bankAccount = BankAccount.Create("BNK1", "Main Operating Account", "First National", "0011", cash.Id);
        var reconciliation = BankReconciliation.Create(bankAccount.Id, new DateOnly(2026, 1, 31), 5000m);

        _fixture.DbContext.Accounts.Add(cash);
        _fixture.DbContext.BankAccounts.Add(bankAccount);
        _fixture.DbContext.BankReconciliations.Add(reconciliation);
        _fixture.DbContext.SaveChanges();

        _reconciliationId = reconciliation.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private AddBankStatementLineCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    [Fact]
    public async Task Handle_ValidLine_AddsItToTheReconciliation()
    {
        var command = new AddBankStatementLineCommand(_reconciliationId, new DateOnly(2026, 1, 15), "Deposit", 500m, "REF1");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var reconciliation = await _fixture.DbContext.BankReconciliations.Include(r => r.StatementLines).FirstAsync(r => r.Id == _reconciliationId);
        var line = Assert.Single(reconciliation.StatementLines);
        Assert.Equal(result.Value, line.Id);
        Assert.Equal(500m, line.Amount);
        Assert.Equal("REF1", line.ReferenceNumber);
    }

    [Fact]
    public async Task Handle_ZeroAmount_Fails()
    {
        var command = new AddBankStatementLineCommand(_reconciliationId, new DateOnly(2026, 1, 15), null, 0m, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankStatementLine.Invalid", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentReconciliation_Fails()
    {
        var command = new AddBankStatementLineCommand(Guid.NewGuid(), new DateOnly(2026, 1, 15), null, 500m, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankStatementLine.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
