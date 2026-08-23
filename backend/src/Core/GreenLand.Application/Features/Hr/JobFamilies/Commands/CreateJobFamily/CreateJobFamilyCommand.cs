using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.JobFamilies.Commands.CreateJobFamily;

public sealed record CreateJobFamilyCommand(string Code, string Name, string? ArabicName) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:job-families:write";
}
