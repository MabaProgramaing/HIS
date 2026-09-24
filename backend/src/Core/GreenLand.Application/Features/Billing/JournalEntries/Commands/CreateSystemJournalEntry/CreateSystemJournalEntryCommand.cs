using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateJournalEntry;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.CreateSystemJournalEntry;

/// <summary>
/// Drafts a journal entry on behalf of the system rather than a signed-in person (HIS-182).
///
/// <para>
/// <b>The defect this exists to close.</b> <c>InventoryCostToJournalHandler</c> sent
/// <see cref="CreateJournalEntryCommand"/>, which declares
/// <c>PermissionCode => "billing:journal-entries:write"</c>. The in-process publisher re-raises an
/// integration event <b>inside the triggering request's scope</b>, so that command ran <b>as whoever moved
/// the stock</b> — and no seeded role holds a single <c>billing:</c> permission. A storekeeper receiving
/// goods produced a costed movement that <c>AuthorizationBehavior</c> refused at the ledger door, recorded
/// as a rejected posting. The re-drive built to recover those rows could never succeed either: the
/// dispatcher is a <c>BackgroundService</c> with no <c>HttpContext</c>, so every retry failed
/// <c>Auth.Unauthenticated</c>, for every message and every user.
/// </para>
///
/// <para>
/// <b>Why a second command rather than removing the permission from the first.</b>
/// <see cref="CreateJournalEntryCommand"/> is the finance endpoint, and HIS-157 has just finished building
/// maker-checker around it; marking it system-dispatched would take authorization off the <em>human</em>
/// path, which is the opposite of the intent. Nor is the answer to grant a warehouse role
/// <c>billing:journal-entries:write</c> — that hands stock staff the ability to write journal entries by
/// hand, which is the separation maker-checker exists for. So this follows the pattern the repository
/// already ships: <c>ExpireStaleReservationsCommand</c> (system) beside
/// <c>RequestReservationExpirySweepCommand</c> (permission-gated), one shared handler underneath.
/// </para>
///
/// <para>
/// <b>It carries its own drafter instead of reading one.</b> <c>CreatedByUserId</c> is a parameter because
/// an automated posting has no maker: <c>JournalEntry.CreatedByUserId</c>'s own doc comment says null is
/// correct for "system-derived" entries, and every maker-checker rule reads <c>is not null &amp;&amp;</c>,
/// so a null drafter is not a refusal — it is the honest statement that nobody drafted it. The human path
/// passes the caller's id; the inventory bridge passes null.
/// </para>
/// </summary>
public sealed record CreateSystemJournalEntryCommand(
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description,
    IReadOnlyList<CreateJournalEntryLineInput> Lines,
    string? SourceType = null,
    Guid? SourceId = null,
    Guid? CreatedByUserId = null)
    : ICommand<Result<Guid>>, ISystemDispatchedRequest;
