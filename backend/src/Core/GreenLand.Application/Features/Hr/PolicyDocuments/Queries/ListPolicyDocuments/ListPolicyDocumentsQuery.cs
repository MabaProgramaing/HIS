using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PolicyDocuments.DTOs;

namespace GreenLand.Application.Features.Hr.PolicyDocuments.Queries.ListPolicyDocuments;

public sealed record ListPolicyDocumentsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<PolicyDocumentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:policy-documents:read";
}
