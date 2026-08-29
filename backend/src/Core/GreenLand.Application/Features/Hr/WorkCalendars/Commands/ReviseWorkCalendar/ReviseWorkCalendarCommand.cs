using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkCalendars.Commands.ReviseWorkCalendar;

/// <summary>Creates a brand-new <see cref="Domain.Entities.Hr.WorkCalendar"/> row effective from
/// <see cref="EffectiveFrom"/> rather than mutating <paramref name="PreviousCalendarId"/> -- attendance
/// already calculated under the old weekend definition keeps whatever classification it was given at the
/// time.</summary>
public sealed record ReviseWorkCalendarCommand(Guid PreviousCalendarId, DateOnly EffectiveFrom, DayOfWeek WeekendDay1, DayOfWeek? WeekendDay2)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:work-calendars:write";
}
