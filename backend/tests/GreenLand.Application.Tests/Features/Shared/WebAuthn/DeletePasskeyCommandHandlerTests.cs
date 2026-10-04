using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Shared.WebAuthn.Commands.DeletePasskey;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Shared.WebAuthn;

/// <summary>
/// Deleting a passkey is scoped to the caller (HIS-237).
///
/// <para>
/// <b>Why this file exists.</b> <c>DeletePasskeyCommand</c> is one of five <c>ISelfScopedRequest</c>
/// implementors that accept an id, and the marker exempts it from the permission guard on the promise that it
/// <i>"acts only on the caller's own rows."</i> <c>SelfScopedRequestGuardTests</c> can see that the parameter
/// names a resource rather than a subject; it <b>cannot</b> see whether the handler scopes the lookup, and that
/// is the half that matters. Its two siblings had behavioural coverage already —
/// <c>RevokeSession_OwnedByAnotherUser_ReturnsNotFoundAndDoesNotRevoke</c> and
/// <c>MarkRead_OnSomeoneElsesNotification_IsNotFound</c> — and <b>this one had none: no test in the solution
/// constructed <c>DeletePasskeyCommandHandler</c></b>. The existing passkey tests cover ceremony payload
/// shapes, not this handler.
/// </para>
///
/// <para>
/// <b>Not found rather than forbidden</b>, matching what the two siblings do and what
/// <c>MarkNotificationReadCommandHandler</c> says in its own comment: <i>"Someone else's notification is 'not
/// found', not 'forbidden': the id itself says nothing."</i> Answering 403 would confirm that the id exists.
/// </para>
/// </summary>
public sealed class DeletePasskeyCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeAuditService _audit = new();

    [Fact]
    public async Task AnotherUsersPasskey_IsNotFound_AndIsNotDeleted()
    {
        // THE assertion the marker's promise rests on: naming somebody else's row must not reach it.
        var (caller, other) = await TwoUsersAsync();
        var theirs = await PasskeyAsync(other, "Their laptop");

        var result = await HandleAsync(caller, theirs.Id);

        Assert.True(result.IsFailure);
        Assert.Equal("Passkey.NotFound", result.FirstError.Code);

        // Still there: the refusal is real, not a message in front of a delete.
        Assert.True(await _fixture.DbContext.WebAuthnCredentials.AsNoTracking().AnyAsync(c => c.Id == theirs.Id));

        // And nothing was audited as a success against the caller.
        Assert.Empty(_audit.Events);
    }

    [Fact]
    public async Task TheCallersOwnPasskey_IsDeleted()
    {
        // The control. A handler that refused everything would satisfy the test above and be useless.
        var (caller, _) = await TwoUsersAsync();
        var mine = await PasskeyAsync(caller, "My laptop");

        var result = await HandleAsync(caller, mine.Id);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        // Soft-deleted, so the global query filter hides it from an ordinary read.
        Assert.False(await _fixture.DbContext.WebAuthnCredentials.AsNoTracking().AnyAsync(c => c.Id == mine.Id));
        Assert.Single(_audit.Events);
    }

    [Fact]
    public async Task APasskeyThatDoesNotExist_IsTheSameNotFound()
    {
        // The id says nothing either way: an unknown id and somebody else's id must be indistinguishable, or
        // the difference between them tells a caller which ids are real.
        var (caller, _) = await TwoUsersAsync();

        var result = await HandleAsync(caller, Guid.CreateVersion7());

        Assert.True(result.IsFailure);
        Assert.Equal("Passkey.NotFound", result.FirstError.Code);
    }

    // ---- fixture -----------------------------------------------------------------------------------

    private async Task<(Guid Caller, Guid Other)> TwoUsersAsync()
    {
        var caller = AppUser.Create(
            "caller", "hash", PersonName.Create("Cal", "Ler"), ContactInfo.Create("caller@example.test"));

        var other = AppUser.Create(
            "other", "hash", PersonName.Create("Oth", "Er"), ContactInfo.Create("other@example.test"));

        _fixture.DbContext.AppUsers.AddRange(caller, other);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return (caller.Id, other.Id);
    }

    private async Task<WebAuthnCredential> PasskeyAsync(Guid ownerId, string nickname)
    {
        var credential = WebAuthnCredential.Create(ownerId, [1, 2, 3], [4, 5, 6], signCount: 0, nickname);

        _fixture.DbContext.WebAuthnCredentials.Add(credential);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return credential;
    }

    private Task<Result> HandleAsync(Guid callerId, Guid passkeyId) =>
        new DeletePasskeyCommandHandler(
                _fixture.UnitOfWork,
                new FakeCurrentUserService { UserId = callerId },
                _audit)
            .Handle(new DeletePasskeyCommand(passkeyId), CancellationToken.None);

    public void Dispose() => _fixture.Dispose();
}
