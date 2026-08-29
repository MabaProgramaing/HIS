using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkCalendars.Commands.SetWorkCalendarActive;

public sealed record SetWorkCalendarActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:work-calendars:write";
}
