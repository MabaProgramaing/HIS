using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Goals.Commands.SetGoalManagerRating;

public sealed record SetGoalManagerRatingCommand(Guid Id, decimal Rating) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:goals:write";
}
