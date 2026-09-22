using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.AssetCategories.Commands.SetAssetCategoryActive;

public sealed record SetAssetCategoryActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:asset-categories:write";
}
