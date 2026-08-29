using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.HrRequestTypes.Commands.CreateHrRequestType;

public sealed record CreateHrRequestTypeCommand(
    string Code, string Name, HrRequestInitiator AllowedInitiator, bool RequiresAttachment, string? ArabicName, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:request-types:write";
}
