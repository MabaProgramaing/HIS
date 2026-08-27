using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Candidates.DTOs;

namespace GreenLand.Application.Features.Hr.Candidates.Queries.GenerateCvExtraction;

public sealed record GenerateCvExtractionQuery(Guid CandidateId) : IQuery<Result<CandidateCvExtractionDto>>, IRequirePermission
{
    public string PermissionCode => "hr:candidates:write";
}
