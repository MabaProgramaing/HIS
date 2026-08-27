using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.JournalEntries.Commands.ReverseJournalEntry;

/// <summary>The caller chooses which period the reversal posts into (spec §158) -- usually the
/// current open period, not necessarily the original entry's period, since that one may have been
/// closed since the original was posted.</summary>
public sealed record ReverseJournalEntryCommand(Guid Id, Guid FiscalPeriodId, DateOnly EntryDate, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:reverse";
}
