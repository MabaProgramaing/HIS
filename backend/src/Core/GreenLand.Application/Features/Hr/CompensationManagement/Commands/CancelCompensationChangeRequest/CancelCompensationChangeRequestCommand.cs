using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.CancelCompensationChangeRequest;

public sealed record CancelCompensationChangeRequestCommand(Guid Id, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:compensation:write";
}
