using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Candidates.Queries.DownloadCandidateDocument;

public sealed record DownloadCandidateDocumentQuery(Guid Id) : IQuery<Result<CandidateDocumentFileDto>>, IRequirePermission
{
    public string PermissionCode => "hr:candidates:read";
}
