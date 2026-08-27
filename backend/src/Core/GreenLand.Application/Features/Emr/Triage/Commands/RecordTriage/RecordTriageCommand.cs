using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Triage.Commands.RecordTriage;

public sealed record RecordTriageCommand(
    Guid PatientId,
    Guid EncounterId,
    int AcuityLevel,
    string? PresentingComplaint,
    Guid? PresentingComplaintItemId = null,
    int? PainScore = null,
    Guid? ConsciousnessLevelItemId = null,
    string? ConsciousnessLevel = null,
    string? ImmediateRisks = null,
    bool IsolationRequired = false,
    string? IsolationReason = null,
    Guid? VitalSignsId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:triage:write";
}
