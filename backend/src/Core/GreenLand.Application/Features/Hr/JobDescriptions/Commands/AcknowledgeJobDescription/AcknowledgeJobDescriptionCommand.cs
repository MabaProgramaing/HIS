using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Commands.AcknowledgeJobDescription;

public sealed record AcknowledgeJobDescriptionCommand(Guid JobDescriptionId, Guid EmployeeId, string SignedBy) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:job-descriptions:write";
}
