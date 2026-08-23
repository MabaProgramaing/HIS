using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Problems.Commands.UpdateProblemStatus;

public sealed record UpdateProblemStatusCommand(Guid Id, ProblemStatus Status, DateOnly? ResolvedDate)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:problems:write";
}
