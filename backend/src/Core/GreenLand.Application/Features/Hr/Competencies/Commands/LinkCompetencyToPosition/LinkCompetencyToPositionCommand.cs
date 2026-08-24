using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Competencies.Commands.LinkCompetencyToPosition;

public sealed record LinkCompetencyToPositionCommand(Guid PositionId, Guid CompetencyId, bool IsMandatory) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:competencies:write";
}
