using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Shifts.Commands.CreateShift;

public sealed record CreateShiftCommand(
    Guid FacilityId,
    string Code,
    string Name,
    ShiftType Type,
    TimeOnly StartTime,
    TimeOnly EndTime,
    bool CrossesMidnight,
    int BreakMinutes,
    int GracePeriodMinutes,
    decimal MinimumHours,
    decimal MaximumHours,
    TimeOnly? NightWindowStart,
    TimeOnly? NightWindowEnd,
    DayOfWeek? WeekendDay1,
    DayOfWeek? WeekendDay2) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:shifts:write";
}
