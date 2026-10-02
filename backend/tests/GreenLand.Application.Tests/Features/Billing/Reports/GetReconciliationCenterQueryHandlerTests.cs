using GreenLand.Application.Features.Billing.Reports.Queries.GetReconciliationCenter;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Tests.Features.Billing.Reports;

/// <summary>Confirms the dashboard composes every individual reconciliation correctly, and that
/// the Bank section is included or omitted purely based on the caller's own permission -- the same
/// "each section only shown to someone who could open the records behind it" rule the Alerts
/// dashboard already follows, proven here rather than assumed.</summary>
public class GetReconciliationCenterQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public GetReconciliationCenterQueryHandlerTests()
    {
        var currency = Currency.Create("USD", "US Dollar", "$", 2, isBaseCurrency: true);
        _fixture.DbContext.Currencies.Add(currency);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private GetReconciliationCenterQueryHandler CreateHandler(FakeCurrentUserService currentUser) => new(_fixture.DbContext, currentUser);

    [Fact]
    public async Task Handle_CallerWithoutBankPermission_OmitsTheBankSectionButStillReturnsEverythingElse()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["billing:journal-entries:read"] };

        var result = await CreateHandler(currentUser).Handle(new GetReconciliationCenterQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.Ar);
        Assert.NotNull(result.Value.Ap);
        Assert.NotNull(result.Value.Tax);
        Assert.NotNull(result.Value.FixedAsset);
        Assert.Null(result.Value.Bank);
    }

    [Fact]
    public async Task Handle_CallerWithBankPermission_IncludesTheBankSection()
    {
        var currentUser = new FakeCurrentUserService { GrantedPermissions = ["billing:journal-entries:read", "billing:bank-reconciliations:read"] };

        var result = await CreateHandler(currentUser).Handle(new GetReconciliationCenterQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.Bank);
    }

    public void Dispose() => _fixture.Dispose();
}
