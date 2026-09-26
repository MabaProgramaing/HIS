using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkCalendars.Commands.CreateWorkCalendar;

/// <summary><paramref name="FacilityId"/> null means a company-wide calendar, matching
/// <see cref="Domain.Entities.Hr.SchedulingPolicy"/>'s own convention.</summary>
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]
public sealed record CreateWorkCalendarCommand(Guid? FacilityId, DateOnly EffectiveFrom, DayOfWeek WeekendDay1, DayOfWeek? WeekendDay2)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:work-calendars:write";
}
