using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Accruals.Commands.ReverseAccrual;

/// <summary>Reverses a Posted accrual once the real invoice actually arrives (spec §118) -- the
/// same "system-generated correcting entry, drive it straight through Post" shape
/// <c>ReverseJournalEntryCommand</c> already uses for its own reversals.</summary>
public sealed record ReverseAccrualCommand(Guid Id, Guid FiscalPeriodId, DateOnly EntryDate, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:accruals:write";
}
