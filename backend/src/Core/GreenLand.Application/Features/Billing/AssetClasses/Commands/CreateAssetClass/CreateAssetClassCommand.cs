using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.AssetClasses.Commands.CreateAssetClass;

public sealed record CreateAssetClassCommand(string Code, string Name, Guid AssetCategoryId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:asset-classes:write";
}
