using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.JobGrades.Commands.CreateJobGrade;

public sealed record CreateJobGradeCommand(string Code, string Name, int Level, string? ArabicName) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:job-grades:write";
}
