using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;

namespace GreenLand.Application.Features.Hr.Documents.Queries.DownloadEmployeeDocument;

public sealed record DownloadEmployeeDocumentQuery(Guid Id) : IQuery<Result<EmployeeDocumentFileDto>>, IRequirePermission
{
    public string PermissionCode => "hr:documents:read";
}
