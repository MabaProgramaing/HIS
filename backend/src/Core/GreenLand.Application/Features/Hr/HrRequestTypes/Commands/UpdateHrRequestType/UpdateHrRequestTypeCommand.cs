using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.HrRequestTypes.Commands.UpdateHrRequestType;

public sealed record UpdateHrRequestTypeCommand(
    Guid Id, string Name, HrRequestInitiator AllowedInitiator, bool RequiresAttachment, string? ArabicName, string? Description)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:request-types:write";
}
