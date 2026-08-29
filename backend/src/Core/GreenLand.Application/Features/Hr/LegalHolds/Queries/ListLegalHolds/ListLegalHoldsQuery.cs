using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LegalHolds.DTOs;

namespace GreenLand.Application.Features.Hr.LegalHolds.Queries.ListLegalHolds;

public sealed record ListLegalHoldsQuery(Guid? EmployeeId = null, bool IncludeLifted = false)
    : IQuery<Result<IReadOnlyList<LegalHoldDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:legal-holds:read";
}
