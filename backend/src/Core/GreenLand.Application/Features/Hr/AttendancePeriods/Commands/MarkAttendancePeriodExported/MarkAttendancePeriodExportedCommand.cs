using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Commands.MarkAttendancePeriodExported;

public sealed record MarkAttendancePeriodExportedCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:write";
}
