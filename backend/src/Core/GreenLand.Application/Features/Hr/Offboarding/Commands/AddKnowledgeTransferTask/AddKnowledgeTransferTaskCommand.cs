using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.AddKnowledgeTransferTask;

public sealed record AddKnowledgeTransferTaskCommand(
    Guid CaseId, string Description, Guid? SuccessorEmployeeId, DateOnly DueDate) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:offboarding:write";

    public string EntityName => "KnowledgeTransferTask";
}
