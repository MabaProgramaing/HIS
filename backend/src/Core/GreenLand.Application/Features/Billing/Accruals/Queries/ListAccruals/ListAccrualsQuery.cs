using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Accruals.DTOs;

namespace GreenLand.Application.Features.Billing.Accruals.Queries.ListAccruals;

public sealed record ListAccrualsQuery(string? Status) : IQuery<Result<IReadOnlyList<AccrualDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:accruals:read";
}
