using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.DimensionEmployees.Commands.SetEmployeeActive;

public sealed record SetEmployeeActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:dimension-employees:write";
}
