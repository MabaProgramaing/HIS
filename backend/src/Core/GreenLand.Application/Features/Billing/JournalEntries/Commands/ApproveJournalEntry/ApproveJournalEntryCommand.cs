using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.ApproveJournalEntry;

/// <summary>A distinct permission from <c>billing:journal-entries:write</c> so the person approving
/// isn't necessarily the same one who drafted the entry (maker-checker, spec §58).</summary>
public sealed record ApproveJournalEntryCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:approve";
}
