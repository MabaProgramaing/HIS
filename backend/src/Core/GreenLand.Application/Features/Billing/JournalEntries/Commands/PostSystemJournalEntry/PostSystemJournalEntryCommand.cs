using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.PostSystemJournalEntry;

/// <summary>
/// Books and posts a journal entry on behalf of the system, because a business event elsewhere
/// (an inventory movement) has already decided it must exist.
///
/// Deliberately does not implement <c>IRequirePermission</c>. The entry is caused by an event, not by
/// the person whose request happened to trigger it -- and that person (a storekeeper receiving goods)
/// will not hold billing write access, so demanding it would make the posting fail exactly when it is
/// needed. It is never exposed through a controller; only in-process handlers send it, and it is
/// <see cref="ISystemDispatchedRequest"/> so the outbox re-drive (no HttpContext) can run it too (HIS-182).
///
/// The source reference is an idempotency key: a second posting for the same pair is refused with
/// <see cref="JournalEntryBuilder.DuplicateSourceReferenceErrorCode"/> (HIS-223). No drafter is recorded,
/// because nobody drafted it (see <c>JournalEntry.CreatedByUserId</c>).
/// </summary>
public sealed record PostSystemJournalEntryCommand(
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string Description,
    string SourceType,
    Guid SourceId,
    IReadOnlyList<CreateJournalEntryLineInput> Lines)
    : ICommand<Result<Guid>>, ISystemDispatchedRequest;
