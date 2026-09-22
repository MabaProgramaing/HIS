using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CustomDimensions.Commands.CreateCustomDimension;

public sealed record CreateCustomDimensionCommand(string Code, string Name) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:custom-dimensions:write";
}
