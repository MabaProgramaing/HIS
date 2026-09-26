using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateSystemJournalEntry;
using MediatR;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>
/// Captures the commands a handler dispatches instead of executing them.
///
/// Used where the question is "what did this decide to post", not "does the command it posts work" —
/// the latter has its own tests, and routing through a real pipeline would make a failure in either
/// look identical.
///
/// <para>
/// <b>What it cannot see, which is worth stating because it hid a real defect for two tasks (HIS-182).</b>
/// This double returns success without running the MediatR pipeline, so <c>AuthorizationBehavior</c> never
/// executes. <c>InventoryCostToJournalHandler</c> was sending a command gated on
/// <c>billing:journal-entries:write</c> — refused in production for every role that moves stock — and every
/// test in <c>InventoryCostToJournalHandlerTests</c> passed throughout, because the refusal happens in a
/// behaviour this double replaces. Tests that need the answer to "would this be allowed" build a real
/// pipeline; see <c>InventoryCostToJournalAuthorizationTests</c>.
/// </para>
/// </summary>
public sealed class RecordingSender : ISender
{
    public List<CreateSystemJournalEntryCommand> JournalEntries { get; } = [];

    public List<object> Sent { get; } = [];

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        Sent.Add(request);

        if (request is CreateSystemJournalEntryCommand journalEntry)
        {
            JournalEntries.Add(journalEntry);

            if (Result.Success(Guid.NewGuid()) is TResponse success)
                return Task.FromResult(success);
        }

        return Task.FromResult(default(TResponse)!);
    }

    public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
        where TRequest : IRequest
    {
        Sent.Add(request!);
        return Task.CompletedTask;
    }

    public Task<object?> Send(object request, CancellationToken cancellationToken = default)
    {
        Sent.Add(request);
        return Task.FromResult<object?>(null);
    }

    public IAsyncEnumerable<TResponse> CreateStream<TResponse>(
        IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Streaming is not used by the handlers this double serves.");

    public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Streaming is not used by the handlers this double serves.");
}
