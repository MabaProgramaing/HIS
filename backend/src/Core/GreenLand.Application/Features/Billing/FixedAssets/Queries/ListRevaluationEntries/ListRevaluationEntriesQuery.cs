using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FixedAssets.DTOs;

namespace GreenLand.Application.Features.Billing.FixedAssets.Queries.ListRevaluationEntries;

public sealed record ListRevaluationEntriesQuery(Guid FixedAssetId) : IQuery<Result<IReadOnlyList<RevaluationEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:read";
}
