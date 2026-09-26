using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Calendar.DTOs;

namespace GreenLand.Application.Features.Hr.Calendar.Queries.GetHrCalendarEvents;

/// <summary>
/// Spec §104's centralized HR Calendar, for the inclusive date window [<see cref="From"/>,
/// <see cref="To"/>]. A null/empty <see cref="Categories"/> returns every category in
/// <see cref="HrCalendarEventCategory.All"/>; otherwise only the named ones (matched case-insensitively)
/// are queried.
/// </summary>
[CrossFacilityByDesign(
    "NOT SETTLED (HIS-150). This reads across facilities today and nobody has decided that it should. It is an ordinary read over people, money or analytics, so the likely correct answer is IFacilityScopedReportQuery -- but making that change alters behaviour and is the follow-on, not this classification pass. Counted by FacilityScopeCoverageTests so it cannot be quietly forgotten.",
    Pending = true)]
public sealed record GetHrCalendarEventsQuery(
    DateOnly From,
    DateOnly To,
    Guid? FacilityId = null,
    IReadOnlyList<string>? Categories = null) : IQuery<Result<IReadOnlyList<HrCalendarEventDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:dashboards:read";
}
