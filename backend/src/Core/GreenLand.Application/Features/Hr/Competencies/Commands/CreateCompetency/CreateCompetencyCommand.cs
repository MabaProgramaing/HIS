using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Competencies.Commands.CreateCompetency;

public sealed record CreateCompetencyCommand(string Code, string Name, string? Description, CompetencyType Type) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:competencies:write";
}
