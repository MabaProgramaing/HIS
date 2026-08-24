using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Commands.ActivateJobDescription;

public sealed record ActivateJobDescriptionCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:job-descriptions:write";
}
