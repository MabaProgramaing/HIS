using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.SalaryStructures.DTOs;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Queries.ListSalaryBands;

public sealed record ListSalaryBandsQuery(Guid? JobGradeId, Guid? FacilityId, bool? IsActive, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<SalaryBandDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:salary-structures:read";
}
