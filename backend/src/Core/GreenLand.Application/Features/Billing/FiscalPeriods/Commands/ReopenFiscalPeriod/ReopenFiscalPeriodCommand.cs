using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FiscalPeriods.Commands.ReopenFiscalPeriod;

/// <summary>Reopening a closed fiscal period is a high-privilege, audited action (spec §4) -- gated
/// behind a distinct permission from ordinary create/close so it isn't granted by the routine
/// write permission.</summary>
public sealed record ReopenFiscalPeriodCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:fiscal-periods:reopen";
}
