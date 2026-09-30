using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesChannels.DTOs;

namespace GreenLand.Application.Features.Billing.SalesChannels.Queries.ListSalesChannels;

public sealed record ListSalesChannelsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<SalesChannelDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-channels:read";
}
