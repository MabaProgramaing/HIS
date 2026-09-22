using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.AssetCategories.Commands.CreateAssetCategory;

public sealed record CreateAssetCategoryCommand(string Code, string Name) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:asset-categories:write";
}
