using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;

namespace GreenLand.Application.Features.Hr.Offboarding.Queries.ListKnowledgeTransferTasks;

public sealed record ListKnowledgeTransferTasksQuery(Guid CaseId) : IQuery<Result<IReadOnlyList<KnowledgeTransferTaskDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:offboarding:read";
}
