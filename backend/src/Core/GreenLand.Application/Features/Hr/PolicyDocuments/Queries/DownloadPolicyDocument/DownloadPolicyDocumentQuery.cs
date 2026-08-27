using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PolicyDocuments.Queries.DownloadPolicyDocument;

public sealed record DownloadPolicyDocumentQuery(Guid Id) : IQuery<Result<PolicyDocumentFileDto>>, IRequirePermission
{
    public string PermissionCode => "hr:policy-documents:read";
}
