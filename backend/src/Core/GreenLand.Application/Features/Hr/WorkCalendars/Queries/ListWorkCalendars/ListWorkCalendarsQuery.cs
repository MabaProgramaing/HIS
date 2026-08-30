using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkCalendars.DTOs;

namespace GreenLand.Application.Features.Hr.WorkCalendars.Queries.ListWorkCalendars;

public sealed record ListWorkCalendarsQuery(Guid? FacilityId = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<WorkCalendarDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:work-calendars:read";
}
