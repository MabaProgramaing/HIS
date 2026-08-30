using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteKnowledgeTransferTask;

public sealed record CompleteKnowledgeTransferTaskCommand(Guid TaskId) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:offboarding:write";

    public string EntityName => "KnowledgeTransferTask";

    public string? EntityId => TaskId.ToString();
}
