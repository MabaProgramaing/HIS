using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Surveys.Commands.PublishSurvey;

public sealed record PublishSurveyCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:surveys:write";
}
