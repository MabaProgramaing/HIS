using GreenLand.Application.Features.Billing.Accounts.Commands.CreateAccount;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Accounts;

public class CreateAccountCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateAccountCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidAccount_CreatesAccount()
    {
        var command = new CreateAccountCommand("1010", "Cash", AccountType.Asset, true, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var account = await _fixture.DbContext.Accounts.FirstAsync(a => a.Id == result.Value);
        Assert.Equal("1010", account.Code);
        Assert.True(account.IsPostingAccount);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.Accounts.Add(Account.Create("1010", "Cash", AccountType.Asset, isPostingAccount: true));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateAccountCommand("1010", "Duplicate", AccountType.Asset, true, null);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Account.CodeTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_NonExistentParent_FailsNotFound()
    {
        var command = new CreateAccountCommand("1011", "Petty Cash", AccountType.Asset, true, Guid.NewGuid());

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Account.ParentNotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
