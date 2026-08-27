using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Assets.Commands.IssueEmployeeAsset;

public sealed record IssueEmployeeAssetCommand(
    Guid EmployeeId,
    AssetType AssetType,
    DateOnly IssueDate,
    AssetCondition Condition,
    string? AssetName,
    string? SerialNumber,
    DateOnly? ReturnDueDate,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:assets:write";
}
