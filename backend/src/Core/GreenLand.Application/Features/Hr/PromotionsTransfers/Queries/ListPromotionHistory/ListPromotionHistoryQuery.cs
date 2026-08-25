using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PromotionsTransfers.DTOs;

namespace GreenLand.Application.Features.Hr.PromotionsTransfers.Queries.ListPromotionHistory;

/// <summary>Reads promotion history directly off the <c>EmploymentAssignment</c> ledger's rows tagged
/// <see cref="Domain.Entities.Hr.AssignmentChangeType.Promotion"/> -- no separate promotion-history table.</summary>
public sealed record ListPromotionHistoryQuery(Guid? EmployeeId, int PageNumber, int PageSize)
    : IQuery<Result<PagedResult<PromotionHistoryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:promotions:read";
}
