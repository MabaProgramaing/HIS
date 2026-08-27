using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ServiceBreaks.Commands.CloseServiceBreak;

public sealed record CloseServiceBreakCommand(Guid ServiceBreakId, DateOnly BreakEnd) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:service-breaks:write";
}
