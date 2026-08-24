using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Documents.Queries.ListEmployeeDocuments;

public sealed record ListEmployeeDocumentsQuery(
    Guid? EmployeeId = null,
    DocumentType? DocumentType = null,
    bool CurrentVersionOnly = true,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<EmployeeDocumentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:documents:read";
}
