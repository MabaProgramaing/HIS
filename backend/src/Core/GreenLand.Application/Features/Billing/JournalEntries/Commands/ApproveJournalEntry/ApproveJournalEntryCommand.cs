using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.ApproveJournalEntry;

/// <summary>
/// A distinct permission from <c>billing:journal-entries:write</c> so the person approving isn't
/// necessarily the same one who drafted the entry (maker-checker, spec §58).
///
/// <para>
/// <b>Until HIS-157 that sentence was the whole of it.</b> The permission made a separate approver
/// <em>possible</em>; nothing made one <em>necessary</em>, because this command carries no approver and
/// nothing compared the drafter to whoever ran it. One person holding both codes could draft, approve
/// and post alone. The handler now refuses it, the way
/// <c>ApprovePayrollRunCommandHandler</c> already did.
/// </para></summary>
public sealed record ApproveJournalEntryCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:approve";
}
