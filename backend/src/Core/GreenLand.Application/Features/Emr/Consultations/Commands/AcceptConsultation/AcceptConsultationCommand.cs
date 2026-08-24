using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.AcceptConsultation;

public sealed record AcceptConsultationCommand(Guid Id, Guid ConsultantId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:consultations:write";
}
