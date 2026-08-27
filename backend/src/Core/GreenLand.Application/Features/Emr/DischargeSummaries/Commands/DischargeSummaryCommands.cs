using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.DischargeSummaries.Commands;

public sealed record CreateDischargeSummaryCommand(
    Guid PatientId, Guid EncounterId, Guid? AdmissionId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:discharge:write";
}

public sealed record UpdateDischargeSummaryCommand(
    Guid Id,
    string? AdmissionReason,
    string? AdmissionDiagnosisText,
    Guid? FinalDiagnosisId,
    string? FinalDiagnosisText,
    string? RelevantHistory,
    string? KeyFindings,
    string? ProceduresSummary,
    string? SurgerySummary,
    string? LaboratorySummary,
    string? RadiologySummary,
    string? HospitalCourse,
    string? ConditionAtDischarge,
    string? DischargeMedications,
    string? FollowUpInstructions,
    string? Diet,
    string? Activity,
    string? WarningSigns) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:discharge:write";
}

public sealed record FinalizeDischargeSummaryCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:discharge:write";
}
