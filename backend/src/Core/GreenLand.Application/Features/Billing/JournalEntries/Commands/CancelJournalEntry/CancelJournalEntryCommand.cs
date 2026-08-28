using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.CancelJournalEntry;

public sealed record CancelJournalEntryCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:write";
}
