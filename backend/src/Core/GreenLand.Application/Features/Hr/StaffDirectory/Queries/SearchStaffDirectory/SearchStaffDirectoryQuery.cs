using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffDirectory.DTOs;

namespace GreenLand.Application.Features.Hr.StaffDirectory.Queries.SearchStaffDirectory;

/// <summary>Spec §29: "Search staff by name, employee number, department, job, profession, facility and
/// location subject to permissions." <see cref="Search"/> matches name/employee number/job title in one
/// free-text field -- department/facility/location are their own filters below, since those are
/// selections from a known list in the UI, not free text.</summary>
[CrossFacilityByDesign(
    "NOT SETTLED (HIS-150). This reads across facilities today and nobody has decided that it should. It is an ordinary read over people, money or analytics, so the likely correct answer is IFacilityScopedReportQuery -- but making that change alters behaviour and is the follow-on, not this classification pass. Counted by FacilityScopeCoverageTests so it cannot be quietly forgotten.",
    Pending = true)]
public sealed record SearchStaffDirectoryQuery(
    string? Search, Guid? OrgUnitId, Guid? JobId, Guid? FacilityId, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<StaffDirectoryEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:employees:read";
}
