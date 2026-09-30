using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PublicHolidays.DTOs;

namespace GreenLand.Application.Features.Hr.PublicHolidays.Queries.ListPublicHolidays;
[CrossFacilityByDesign(
    "Admin-managed master data keyed by facility. An HR administrator configuring the estate needs to see every site's, and FacilityId is the selector for which site is being configured rather than a filter concealing the others.")]

public sealed record ListPublicHolidaysQuery(
    Guid? FacilityId = null,
    DateOnly? DateFrom = null,
    DateOnly? DateTo = null,
    bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<PublicHolidayDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:holidays:read";
}
