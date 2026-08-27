using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ComplianceExceptions.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ComplianceExceptions.Queries.ListComplianceExceptions;

public sealed record ListComplianceExceptionsQuery(ComplianceExceptionStatus? Status, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ComplianceExceptionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:compliance-exceptions:read";
}
