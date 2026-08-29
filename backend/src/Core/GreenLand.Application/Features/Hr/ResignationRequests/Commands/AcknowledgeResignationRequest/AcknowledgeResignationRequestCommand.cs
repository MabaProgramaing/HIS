using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ResignationRequests.Commands.AcknowledgeResignationRequest;

public sealed record AcknowledgeResignationRequestCommand(Guid Id, string? Comments) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:resignation-requests:write";

    public string EntityName => "ResignationRequest";

    public string? EntityId => Id.ToString();
}
