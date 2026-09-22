using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.DimensionEmployees.Commands.CreateEmployee;

public sealed record CreateEmployeeCommand(string Code, string Name) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:dimension-employees:write";
}
