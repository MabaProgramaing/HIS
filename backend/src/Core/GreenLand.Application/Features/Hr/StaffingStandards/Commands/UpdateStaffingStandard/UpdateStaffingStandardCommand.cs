using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Commands.UpdateStaffingStandard;

public sealed record UpdateStaffingStandardCommand(
    Guid Id,
    WorkloadMetricType MetricType,
    decimal WorkloadUnitsPerStaff,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:staffing:write";
}
