using GreenLand.Application.Features.Billing.Companies.Commands.CreateCompany;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Companies;

public class CreateCompanyCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateCompanyCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidCompany_CreatesCompany()
    {
        var command = new CreateCompanyCommand("CO1", "Head Office");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.Companies.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("CO1", entity.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.Companies.Add(Company.Create("CO1", "Head Office"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateCompanyCommand("co1", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Company.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
