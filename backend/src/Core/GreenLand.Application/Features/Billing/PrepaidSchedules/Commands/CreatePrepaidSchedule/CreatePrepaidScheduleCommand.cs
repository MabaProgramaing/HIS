using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.PrepaidSchedules.Commands.CreatePrepaidSchedule;

public sealed record CreatePrepaidScheduleLineInput(Guid FiscalPeriodId, decimal Amount);

/// <summary>Defines a lump sum distributed across future fiscal periods (spec §119 Prepayments,
/// §120's own "Total Prepayment: $12,000 / 12 Months / $1,000/Month" Schedule Line example) --
/// created whole, in one call, rather than lines added incrementally over time the way
/// <see cref="Budget"/>'s own lines are, since a prepaid/deferred schedule's whole point is knowing
/// every period's planned amount up front.</summary>
public sealed record CreatePrepaidScheduleCommand(
    PrepaidScheduleType Type,
    Guid PrepaidAccountId,
    Guid RecognitionAccountId,
    string? Description,
    IReadOnlyList<CreatePrepaidScheduleLineInput> Lines,
    Guid? CompanyId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:prepaid-schedules:write";
}
