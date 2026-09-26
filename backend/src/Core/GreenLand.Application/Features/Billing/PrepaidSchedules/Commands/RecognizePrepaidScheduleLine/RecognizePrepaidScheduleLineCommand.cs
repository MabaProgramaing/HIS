using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PrepaidSchedules.Commands.RecognizePrepaidScheduleLine;

/// <summary>Recognizes one period's line of a <see cref="GreenLand.Domain.Entities.Billing.PrepaidSchedule"/> -- posts that period's
/// real Journal Entry immediately (Dr Recognition/Cr Prepaid Asset for PrepaidExpense, Dr Deferred
/// Revenue liability/Cr Recognition for DeferredRevenue) and marks the line Recognized, the same
/// per-period ledger-entry shape <c>RunDepreciationCommand</c> already uses for a Fixed Asset.</summary>
public sealed record RecognizePrepaidScheduleLineCommand(Guid PrepaidScheduleId, Guid LineId, DateOnly EntryDate)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:prepaid-schedules:write";
}
