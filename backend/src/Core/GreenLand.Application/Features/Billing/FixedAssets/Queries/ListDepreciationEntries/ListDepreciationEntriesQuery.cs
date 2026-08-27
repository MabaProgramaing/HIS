using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FixedAssets.DTOs;

namespace GreenLand.Application.Features.Billing.FixedAssets.Queries.ListDepreciationEntries;

public sealed record ListDepreciationEntriesQuery(Guid FixedAssetId) : IQuery<Result<IReadOnlyList<DepreciationEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:read";
}
