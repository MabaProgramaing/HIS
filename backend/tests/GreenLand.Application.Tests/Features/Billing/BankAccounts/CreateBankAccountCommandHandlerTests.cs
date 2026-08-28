using GreenLand.Application.Features.Billing.BankAccounts.Commands.CreateBankAccount;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.BankAccounts;

public class CreateBankAccountCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _cashAccountId;
    private readonly Guid _nonCashAccountId;

    public CreateBankAccountCommandHandlerTests()
    {
        var cash = Account.Create("1010", "Bank -- Main", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        _fixture.DbContext.Accounts.AddRange(cash, revenue);
        _fixture.DbContext.SaveChanges();

        _cashAccountId = cash.Id;
        _nonCashAccountId = revenue.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreateBankAccountCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesBankAccountLinkedToGlAccount()
    {
        var command = new CreateBankAccountCommand("BNK1", "Main Operating Account", "First National", "0011223344", _cashAccountId, "IBAN1", "SWIFT1");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var bankAccount = _fixture.DbContext.BankAccounts.Single(a => a.Id == result.Value);
        Assert.Equal("BNK1", bankAccount.Code);
        Assert.Equal(_cashAccountId, bankAccount.GlAccountId);
        Assert.True(bankAccount.IsActive);
    }

    [Fact]
    public async Task Handle_DuplicateCode_Fails()
    {
        await CreateHandler().Handle(new CreateBankAccountCommand("BNK1", "A", "Bank", "001", _cashAccountId, null, null), CancellationToken.None);

        var result = await CreateHandler().Handle(new CreateBankAccountCommand("bnk1", "B", "Bank", "002", _cashAccountId, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankAccount.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonCashGlAccount_Fails()
    {
        var command = new CreateBankAccountCommand("BNK1", "A", "Bank", "001", _nonCashAccountId, null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankAccount.InvalidGlAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_GlAccountAlreadyLinkedToAnotherBankAccount_Fails()
    {
        await CreateHandler().Handle(new CreateBankAccountCommand("BNK1", "A", "Bank", "001", _cashAccountId, null, null), CancellationToken.None);

        var result = await CreateHandler().Handle(new CreateBankAccountCommand("BNK2", "B", "Bank", "002", _cashAccountId, null, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankAccount.GlAccountTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentGlAccount_Fails()
    {
        var command = new CreateBankAccountCommand("BNK1", "A", "Bank", "001", Guid.NewGuid(), null, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("BankAccount.InvalidGlAccount", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
