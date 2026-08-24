using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Candidates.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Candidates.Queries.ListCandidates;

public sealed record ListCandidatesQuery(
    string? Search = null,
    RecruitmentSource? RecruitmentSource = null,
    bool? IsActive = null,
    bool? IsBlacklisted = null,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<CandidateDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:candidates:read";
}
