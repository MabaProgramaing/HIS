using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Rostering.Commands.CreateRosterRequirement;

public sealed record CreateRosterRequirementCommand(
    Guid OrgUnitId, Guid ShiftId, Guid JobId, DayOfWeek? DayOfWeek, int MinimumCount, int? MinimumJobGradeLevel)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:write";
}
