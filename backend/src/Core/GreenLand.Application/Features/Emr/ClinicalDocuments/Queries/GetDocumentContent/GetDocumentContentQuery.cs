using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.ClinicalDocuments.Queries.GetDocumentContent;

public sealed record GetDocumentContentQuery(Guid Id) : IQuery<Result<DocumentContentResult>>, IRequirePermission
{
    public string PermissionCode => "emr:documents:read";
}

public sealed record DocumentContentResult(Stream Content, string FileName, string ContentType);
