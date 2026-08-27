using GreenLand.Application.Features.Billing.PettyCash.Commands.CreatePettyCashFund;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.PettyCash;

public class CreatePettyCashFundCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _cashAccountId;
    private readonly Guid _nonCashAccountId;

    public CreatePettyCashFundCommandHandlerTests()
    {
        var cash = Account.Create("1050", "Petty Cash", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        var revenue = Account.Create("4000", "Sales Revenue", AccountType.Revenue, isPostingAccount: true);

        _fixture.DbContext.Accounts.AddRange(cash, revenue);
        _fixture.DbContext.SaveChanges();

        _cashAccountId = cash.Id;
        _nonCashAccountId = revenue.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreatePettyCashFundCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCommand_CreatesFundLinkedToGlAccount()
    {
        var command = new CreatePettyCashFundCommand("PCF1", "Front Desk Fund", "Jane Doe", _cashAccountId, 500m);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var fund = _fixture.DbContext.PettyCashFunds.Single(f => f.Id == result.Value);
        Assert.Equal("PCF1", fund.Code);
        Assert.Equal(_cashAccountId, fund.FundAccountId);
        Assert.True(fund.IsActive);
    }

    [Fact]
    public async Task Handle_NonCashGlAccount_Fails()
    {
        var command = new CreatePettyCashFundCommand("PCF1", "A", "Jane Doe", _nonCashAccountId, 500m);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PettyCashFund.InvalidFundAccount", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_GlAccountAlreadyLinkedToAnotherFund_Fails()
    {
        await CreateHandler().Handle(new CreatePettyCashFundCommand("PCF1", "A", "Jane Doe", _cashAccountId, 500m), CancellationToken.None);

        var result = await CreateHandler().Handle(new CreatePettyCashFundCommand("PCF2", "B", "John Doe", _cashAccountId, 500m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PettyCashFund.FundAccountTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_Fails()
    {
        await CreateHandler().Handle(new CreatePettyCashFundCommand("PCF1", "A", "Jane Doe", _cashAccountId, 500m), CancellationToken.None);

        var revenue2 = Account.Create("4001", "Other Revenue", AccountType.Revenue, isPostingAccount: true, isCashAccount: false);
        var cash2 = Account.Create("1051", "Petty Cash 2", AccountType.Asset, isPostingAccount: true, isCashAccount: true);
        _fixture.DbContext.Accounts.AddRange(revenue2, cash2);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await CreateHandler().Handle(new CreatePettyCashFundCommand("pcf1", "B", "John Doe", cash2.Id, 500m), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("PettyCashFund.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
