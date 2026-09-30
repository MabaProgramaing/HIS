using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkCalendars.DTOs;

namespace GreenLand.Application.Features.Hr.WorkCalendars.Queries.ListWorkCalendars;
[CrossFacilityByDesign(
    "Admin-managed master data keyed by facility. An HR administrator configuring the estate needs to see every site's, and FacilityId is the selector for which site is being configured rather than a filter concealing the others.")]

public sealed record ListWorkCalendarsQuery(Guid? FacilityId = null, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<WorkCalendarDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:work-calendars:read";
}
