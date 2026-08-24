using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.SubmitCompensationChangeRequest;

public sealed record SubmitCompensationChangeRequestCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:compensation:write";
}
