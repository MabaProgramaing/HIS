using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CareerDevelopment.Commands.CompleteDevelopmentActivity;

public sealed record CompleteDevelopmentActivityCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:career-development:write";
}
