using GreenLand.Application.Features.Billing.BankReconciliations.Commands.ImportBankStatementLines;
using GreenLand.Application.Features.Billing.BankReconciliations.Import;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.BankReconciliations;

public class ImportBankStatementLinesCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _reconciliationId;

    public ImportBankStatementLinesCommandHandlerTests()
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

    private ImportBankStatementLinesCommandHandler CreateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, new CsvBankStatementParser());

    [Fact]
    public async Task Handle_ValidCsvWithMultipleRows_ImportsEveryLine()
    {
        var csv = "Date,Description,Amount,ReferenceNumber\n2026-01-15,Deposit,500.00,REF1\n2026-01-20,Withdrawal,-120.50,REF2";

        var result = await CreateHandler().Handle(new ImportBankStatementLinesCommand(_reconciliationId, csv), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value);

        var reconciliation = await _fixture.DbContext.BankReconciliations.Include(r => r.StatementLines).FirstAsync(r => r.Id == _reconciliationId);
        Assert.Equal(2, reconciliation.StatementLines.Count);
        Assert.Contains(reconciliation.StatementLines, l => l.Amount == 500.00m && l.ReferenceNumber == "REF1");
        Assert.Contains(reconciliation.StatementLines, l => l.Amount == -120.50m && l.ReferenceNumber == "REF2");
    }

    [Fact]
    public async Task Handle_InvalidRowPartwayThrough_ImportsNothingAtAll()
    {
        var csv = "Date,Description,Amount\n2026-01-15,Deposit,500.00\n2026-01-20,Bad Row,not-a-number";

        var result = await CreateHandler().Handle(new ImportBankStatementLinesCommand(_reconciliationId, csv), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankStatementImport.InvalidFormat", result.FirstError.Code);

        var reconciliation = await _fixture.DbContext.BankReconciliations.Include(r => r.StatementLines).FirstAsync(r => r.Id == _reconciliationId);
        Assert.Empty(reconciliation.StatementLines);
    }

    [Fact]
    public async Task Handle_NonExistentReconciliation_Fails()
    {
        var result = await CreateHandler().Handle(new ImportBankStatementLinesCommand(Guid.NewGuid(), "Date,Description,Amount\n2026-01-15,Deposit,500.00"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankStatementImport.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
