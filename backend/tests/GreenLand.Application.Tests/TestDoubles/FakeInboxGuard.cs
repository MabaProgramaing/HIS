using GreenLand.Application.Common.Integration;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>
/// An in-memory inbox guard for tests that exercise replay behaviour. Keyed on (messageId, source)
/// exactly like the real one, so a message id reused by a different sender is correctly treated as a
/// new message rather than a duplicate.
/// </summary>
public sealed class FakeInboxGuard : IInboxGuard
{
    private readonly HashSet<(string MessageId, string Source)> _processed = [];

    public Task<bool> AlreadyProcessedAsync(string messageId, string source, CancellationToken cancellationToken = default) =>
        Task.FromResult(_processed.Contains((messageId, source)));

    public Task MarkProcessedAsync(
        string messageId, string source, string messageType, string? resultHash = null, CancellationToken cancellationToken = default)
    {
        _processed.Add((messageId, source));
        return Task.CompletedTask;
    }
}
