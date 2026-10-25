using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Accruals.DTOs;

namespace GreenLand.Application.Features.Billing.Accruals.Queries.ListAccruals;

/// <summary>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60),
/// regardless of what is asked for here.</summary>
public sealed record ListAccrualsQuery(string? Status) : IQuery<Result<IReadOnlyList<AccrualDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:accruals:read";

    public Guid? CompanyId { get; set; }
}
