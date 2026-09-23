using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SalaryStructures.DTOs;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Queries.ListSalaryBands;
[CrossFacilityByDesign(
    "Admin-managed master data keyed by facility. An HR administrator configuring the estate needs to see every site's, and FacilityId is the selector for which site is being configured rather than a filter concealing the others.")]

public sealed record ListSalaryBandsQuery(Guid? JobGradeId, Guid? FacilityId, bool? IsActive, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<SalaryBandDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:salary-structures:read";
}
