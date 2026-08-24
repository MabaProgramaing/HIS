using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Competencies.Commands.UnlinkCompetencyFromPosition;

public sealed record UnlinkCompetencyFromPositionCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:competencies:write";
}
