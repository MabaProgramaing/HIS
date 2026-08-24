using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PublicHolidays.DTOs;

namespace GreenLand.Application.Features.Hr.PublicHolidays.Queries.ListPublicHolidays;

public sealed record ListPublicHolidaysQuery(
    Guid? FacilityId = null,
    DateOnly? DateFrom = null,
    DateOnly? DateTo = null,
    bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<PublicHolidayDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:holidays:read";
}
