using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Goals.Commands.SetGoalEmployeeRating;

public sealed record SetGoalEmployeeRatingCommand(Guid Id, decimal Rating) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:goals:write";
}
