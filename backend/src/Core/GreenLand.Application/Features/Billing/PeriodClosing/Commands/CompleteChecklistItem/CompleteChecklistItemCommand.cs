using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.PeriodClosing.Commands.CompleteChecklistItem;

/// <summary>Checks off one task on a period's closing checklist -- a record that a person went and
/// did it using its own dedicated screen (Bank Reconciliation, AR/AP Aging, Run Depreciation, ...),
/// not a re-execution of it. <see cref="PeriodClosingTaskType.PeriodClose"/> is refused until every
/// other task on the same checklist is already checked.</summary>
public sealed record CompleteChecklistItemCommand(Guid ChecklistId, PeriodClosingTaskType TaskType, string? Notes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:period-closing-checklist:write";
}
