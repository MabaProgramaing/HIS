using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.StartDevelopmentActivity;

public sealed record StartDevelopmentActivityCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:career-development:write";
}
