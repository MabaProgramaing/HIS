using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CallBack.Commands.RecordCallBackAttendance;

public sealed record RecordCallBackAttendanceCommand(Guid Id, DateTimeOffset ArrivalAt, DateTimeOffset DepartureAt, decimal WorkedHours, decimal? Compensation)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:call-back:write";
}
