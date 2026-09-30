using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Training.Queries.GetTrainingComplianceMatrix;

/// <summary>
/// The Employee x Mandatory Training matrix (spec §73): one row per employee, each row listing every
/// active mandatory course that applies to them (per <see cref="TrainingCourse"/>'s scoping fields) and
/// that course's live-computed status. OrgUnitId/FacilityId narrow which employees are included, via
/// their current position, for a manageable page size. Paginated at the employee level.
/// </summary>
[CrossFacilityByDesign(
    "NOT SETTLED (HIS-150). This reads across facilities today and nobody has decided that it should. It is an ordinary read over people, money or analytics, so the likely correct answer is IFacilityScopedReportQuery -- but making that change alters behaviour and is the follow-on, not this classification pass. Counted by FacilityScopeCoverageTests so it cannot be quietly forgotten.",
    Pending = true)]
public sealed record GetTrainingComplianceMatrixQuery(Guid? OrgUnitId, Guid? FacilityId, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<TrainingComplianceRowDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:training:read";
}
