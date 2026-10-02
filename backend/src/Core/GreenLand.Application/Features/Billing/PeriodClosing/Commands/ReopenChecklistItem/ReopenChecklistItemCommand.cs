using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.PeriodClosing.Commands.ReopenChecklistItem;

/// <summary>Unchecks a mistakenly-completed task. Reopening Period Close is always allowed;
/// reopening anything else while Period Close is already checked is refused first, since that would
/// leave "everything is done" standing on a task that no longer is.</summary>
public sealed record ReopenChecklistItemCommand(Guid ChecklistId, PeriodClosingTaskType TaskType) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:period-closing-checklist:write";
}
