using GreenLand.Application.Features.Billing.Projects.Commands.CreateProject;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;

using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Billing.Projects;

public class CreateProjectCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private CreateProjectCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_ValidProject_CreatesProject()
    {
        var command = new CreateProjectCommand("PJ1", "Alpha Rollout");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entity = await _fixture.DbContext.Projects.FirstAsync(x => x.Id == result.Value);
        Assert.Equal("PJ1", entity.Code);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsWithConflict()
    {
        _fixture.DbContext.Projects.Add(Project.Create("PJ1", "Alpha Rollout"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var command = new CreateProjectCommand("pj1", "Duplicate");

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Project.CodeTaken", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
