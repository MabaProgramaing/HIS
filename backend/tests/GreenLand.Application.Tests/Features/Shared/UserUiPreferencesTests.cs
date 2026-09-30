using GreenLand.Application.Features.Shared.UiPreferences;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Shared;

/// <summary>
/// Theme and density per user (HIS-070): a user who never changed anything reads the defaults, a
/// write creates one row and a second write replaces it rather than adding another, one user's row
/// is not another's, a value outside the vocabulary is refused before it reaches the handler, and
/// an unidentified caller gets nothing.
/// </summary>
public class UserUiPreferencesTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };

    [Fact]
    public async Task ReadsDefaults_ThenTheWrittenPair_ReplacingRatherThanAdding()
    {
        var read = new GetMyUiPreferencesQueryHandler(_fixture.DbContext, _currentUser);
        var write = new SetMyUiPreferencesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser);

        var initial = await read.Handle(new GetMyUiPreferencesQuery(), CancellationToken.None);
        Assert.True(initial.IsSuccess);
        Assert.Equal(new UserUiPreferencesDto("system", "comfortable"), initial.Value);

        var first = await write.Handle(new SetMyUiPreferencesCommand("Dark", "compact"), CancellationToken.None);
        Assert.True(first.IsSuccess, first.FirstError.Message);
        Assert.Equal(new UserUiPreferencesDto("dark", "compact"), first.Value);

        var second = await write.Handle(new SetMyUiPreferencesCommand("light", "comfortable"), CancellationToken.None);
        Assert.True(second.IsSuccess, second.FirstError.Message);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(1, await _fixture.DbContext.UserUiPreferences.CountAsync());
        var after = await read.Handle(new GetMyUiPreferencesQuery(), CancellationToken.None);
        Assert.Equal(new UserUiPreferencesDto("light", "comfortable"), after.Value);

        // Another user still reads the defaults.
        var other = new FakeCurrentUserService { UserId = Guid.NewGuid() };
        var theirs = await new GetMyUiPreferencesQueryHandler(_fixture.DbContext, other).Handle(new GetMyUiPreferencesQuery(), CancellationToken.None);
        Assert.Equal(UserUiPreferencesDto.Default, theirs.Value);
    }

    [Fact]
    public async Task RefusesAValueOutsideTheVocabulary_AndAnUnidentifiedCaller()
    {
        var validator = new SetMyUiPreferencesCommandValidator();
        Assert.True((await validator.ValidateAsync(new SetMyUiPreferencesCommand("system", "compact"))).IsValid);
        Assert.False((await validator.ValidateAsync(new SetMyUiPreferencesCommand("sepia", "compact"))).IsValid);
        Assert.False((await validator.ValidateAsync(new SetMyUiPreferencesCommand("dark", "dense"))).IsValid);
        Assert.False((await validator.ValidateAsync(new SetMyUiPreferencesCommand("", "compact"))).IsValid);

        Assert.Throws<ArgumentException>(() => UserUiPreference.Create(Guid.NewGuid(), "sepia", "compact"));

        var nobody = new FakeCurrentUserService { UserId = null };
        var read = await new GetMyUiPreferencesQueryHandler(_fixture.DbContext, nobody).Handle(new GetMyUiPreferencesQuery(), CancellationToken.None);
        Assert.True(read.IsFailure);
        var write = await new SetMyUiPreferencesCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, nobody)
            .Handle(new SetMyUiPreferencesCommand("dark", "compact"), CancellationToken.None);
        Assert.True(write.IsFailure);
        Assert.Equal(0, await _fixture.DbContext.UserUiPreferences.CountAsync());
    }

    public void Dispose() => _fixture.Dispose();
}
