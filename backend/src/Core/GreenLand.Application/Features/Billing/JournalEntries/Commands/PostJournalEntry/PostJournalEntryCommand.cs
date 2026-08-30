using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.PostJournalEntry;

public sealed record PostJournalEntryCommand(Guid Id) : ICommand<Result>, IRequirePermission, IBudgetControlledCommand
{
    public string PermissionCode => "billing:journal-entries:approve";

    public Guid JournalEntryId => Id;
}
