using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Commands.CancelOccupationalHealthAssessment;

public sealed record CancelOccupationalHealthAssessmentCommand(Guid Id, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:occupational-health:write";
}
