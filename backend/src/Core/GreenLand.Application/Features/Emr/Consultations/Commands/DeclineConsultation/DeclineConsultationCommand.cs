using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.DeclineConsultation;

public sealed record DeclineConsultationCommand(Guid Id, string Reason, Guid? ReasonItemId = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:consultations:write";
}
