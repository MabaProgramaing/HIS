using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkCalendars.Commands.CreateWorkCalendar;

/// <summary><paramref name="FacilityId"/> null means a company-wide calendar, matching
/// <see cref="Domain.Entities.Hr.SchedulingPolicy"/>'s own convention.</summary>
public sealed record CreateWorkCalendarCommand(Guid? FacilityId, DateOnly EffectiveFrom, DayOfWeek WeekendDay1, DayOfWeek? WeekendDay2)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:work-calendars:write";
}
