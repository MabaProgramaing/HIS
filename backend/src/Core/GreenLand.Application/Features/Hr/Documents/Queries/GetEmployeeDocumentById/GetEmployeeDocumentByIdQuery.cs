using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Documents.DTOs;

namespace GreenLand.Application.Features.Hr.Documents.Queries.GetEmployeeDocumentById;

public sealed record GetEmployeeDocumentByIdQuery(Guid Id) : IQuery<Result<EmployeeDocumentDto>>, IRequirePermission
{
    public string PermissionCode => "hr:documents:read";
}
