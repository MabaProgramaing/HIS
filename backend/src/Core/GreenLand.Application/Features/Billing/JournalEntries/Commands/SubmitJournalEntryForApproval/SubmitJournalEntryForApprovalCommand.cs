using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.SubmitJournalEntryForApproval;

public sealed record SubmitJournalEntryForApprovalCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:write";
}
