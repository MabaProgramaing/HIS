using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Consultations.Commands.RequestConsultation;

public sealed record RequestConsultationCommand(
    Guid PatientId,
    Guid EncounterId,
    string? RequestedSpecialty,
    string ClinicalQuestion,
    OrderPriority Priority,
    Guid? ReferralId,
    Guid? RequestedSpecialtyItemId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:consultations:write";
}
