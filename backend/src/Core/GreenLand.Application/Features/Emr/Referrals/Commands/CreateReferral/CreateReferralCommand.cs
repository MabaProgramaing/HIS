using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Referrals.Commands.CreateReferral;

public sealed record CreateReferralCommand(
    Guid PatientId,
    Guid EncounterId,
    string? Specialty,
    string? Reason,
    OrderPriority Urgency,
    ReferralType ReferralType,
    ReferralDirection Direction,
    Guid? ReceivingProviderId,
    Guid? DiagnosisId,
    string? SupportingNotes,
    Guid? SpecialtyItemId = null,
    Guid? ReasonItemId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:referrals:write";
}
