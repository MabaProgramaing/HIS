using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PeriodClosing.Commands.CreatePeriodClosingChecklist;

/// <summary>Seeds a fiscal period's own month-end close checklist (spec §116) with all twelve fixed
/// tasks, uncompleted. One per period -- a second call for the same period is rejected, not
/// silently returning the existing one, so a caller always knows whether this is the first time.</summary>
public sealed record CreatePeriodClosingChecklistCommand(Guid FiscalPeriodId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:period-closing-checklist:write";
}
