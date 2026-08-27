using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.StaffingStandards.Commands.CreateStaffingStandard;

public sealed record CreateStaffingStandardCommand(
    Guid OrgUnitId,
    Guid JobId,
    WorkloadMetricType MetricType,
    decimal WorkloadUnitsPerStaff,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing:write";
}
