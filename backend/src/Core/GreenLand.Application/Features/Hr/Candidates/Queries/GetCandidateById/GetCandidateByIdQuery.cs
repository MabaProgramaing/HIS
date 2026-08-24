using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Candidates.DTOs;

namespace GreenLand.Application.Features.Hr.Candidates.Queries.GetCandidateById;

public sealed record CandidateDetailDto(
    CandidateDto Candidate,
    List<CandidateEducationDto> Education,
    List<CandidateEmploymentHistoryDto> EmploymentHistory,
    List<CandidateDocumentDto> Documents);

public sealed record GetCandidateByIdQuery(Guid Id) : IQuery<Result<CandidateDetailDto>>, IRequirePermission
{
    public string PermissionCode => "hr:candidates:read";
}
