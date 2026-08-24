using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Overtime.Commands.ValidateOvertimeRequest;

public sealed record ValidateOvertimeRequestCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:overtime:write";
}
