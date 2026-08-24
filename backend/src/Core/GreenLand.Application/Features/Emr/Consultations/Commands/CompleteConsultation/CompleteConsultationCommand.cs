using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.CompleteConsultation;

public sealed record CompleteConsultationCommand(Guid Id, string Response, string? Recommendations, string? FollowUpInstructions)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:consultations:write";
}
