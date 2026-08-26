using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteKnowledgeTransferTask;

public sealed record CompleteKnowledgeTransferTaskCommand(Guid TaskId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:offboarding:write";
}
