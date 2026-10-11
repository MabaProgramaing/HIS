using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FixedAssets.DTOs;

namespace GreenLand.Application.Features.Billing.FixedAssets.Queries.ListFixedAssets;

/// <summary>CompanyId is forced to the caller's own assigned data scope where a restriction applies (spec §60),
/// regardless of what is asked for here.</summary>
public sealed record ListFixedAssetsQuery : IQuery<Result<IReadOnlyList<FixedAssetDto>>>, IRequirePermission, ICompanyScopedQuery
{
    public string PermissionCode => "billing:fixed-assets:read";

    public Guid? CompanyId { get; set; }
}
