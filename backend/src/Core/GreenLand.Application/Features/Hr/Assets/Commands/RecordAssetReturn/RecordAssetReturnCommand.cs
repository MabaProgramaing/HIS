using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Assets.Commands.RecordAssetReturn;

public sealed record RecordAssetReturnCommand(
    Guid Id, DateOnly ReturnDate, AssetCondition ReturnCondition, string? Notes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:assets:write";
}
