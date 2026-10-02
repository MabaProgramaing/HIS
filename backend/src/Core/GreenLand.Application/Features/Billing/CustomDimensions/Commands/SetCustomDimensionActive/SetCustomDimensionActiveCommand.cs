using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CustomDimensions.Commands.SetCustomDimensionActive;

public sealed record SetCustomDimensionActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:custom-dimensions:write";
}
