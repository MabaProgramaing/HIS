using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Surgery.Commands;

// The operative record is written in stages by different people (spec §29), so each stage is its
// own command rather than one large save.

public sealed record BookSurgeryCaseCommand(
    Guid PatientId,
    DateTimeOffset ScheduledFor,
    Guid PrimarySurgeonId,
    Laterality Laterality = Laterality.NotApplicable,
    Guid? PlannedProcedureDefinitionId = null,
    string? PlannedProcedureName = null,
    Guid? EncounterId = null,
    Guid? AdmissionId = null,
    Guid? PreOperativeDiagnosisId = null,
    string? PreOperativeDiagnosisText = null,
    Guid? AnatomicalSiteItemId = null,
    string? AnatomicalSite = null,
    string? Assistants = null,
    string? TheatreLocation = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:surgery:write";
}

public sealed record RecordPreOperativeCommand(
    Guid SurgeryCaseId,
    Guid? ConsentId,
    bool SafetyChecklistCompleted,
    string? PreOperativeAssessment,
    Guid? AsaClassificationItemId,
    string? AsaClassification,
    string? PreOperativeRisks) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:surgery:write";
}

public sealed record StartSurgeryCaseCommand(Guid SurgeryCaseId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:surgery:write";
}

public sealed record RecordIntraOperativeCommand(
    Guid SurgeryCaseId,
    Guid? PerformedProcedureDefinitionId,
    string? PerformedProcedureName,
    string? OperativeFindings,
    string? ImplantsUsed,
    string? MaterialsUsed,
    string? EstimatedBloodLoss,
    string? IntraOperativeComplications,
    int? EstimatedBloodLossMl = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:surgery:write";
}

public sealed record MoveSurgeryCaseToRecoveryCommand(Guid SurgeryCaseId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:surgery:write";
}

public sealed record RecordPostOperativeCommand(
    Guid SurgeryCaseId,
    Guid? PostOperativeDiagnosisId,
    string? PostOperativeDiagnosisText,
    string? RecoveryNotes,
    string? PostOperativeInstructions,
    ProcedureOutcome? Outcome,
    string? OperativeReport) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:surgery:write";
}

/// <summary>Signing closes the case and makes the operative report part of the permanent record.</summary>
public sealed record SignOperativeReportCommand(Guid SurgeryCaseId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:surgery:sign";
}

public sealed record CancelSurgeryCaseCommand(Guid SurgeryCaseId, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:surgery:write";
}

// --- Anaesthesia (spec §30) -------------------------------------------------

public sealed record StartAnaesthesiaAssessmentCommand(
    Guid SurgeryCaseId,
    AnaesthesiaType AnaesthesiaType,
    Guid? AsaClassificationItemId = null,
    string? AsaClassification = null,
    Guid? AirwayAssessmentItemId = null,
    string? AirwayAssessment = null,
    string? RelevantHistory = null,
    string? FastingStatus = null,
    string? AnaesthesiaPlan = null,
    string? IdentifiedRisks = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:anaesthesia:write";
}

public sealed record UpdateAnaesthesiaAssessmentCommand(
    Guid AnaesthesiaRecordId,
    AnaesthesiaType AnaesthesiaType,
    Guid? AsaClassificationItemId,
    string? AsaClassification,
    Guid? AirwayAssessmentItemId,
    string? AirwayAssessment,
    string? RelevantHistory,
    string? FastingStatus,
    string? AnaesthesiaPlan,
    string? IdentifiedRisks) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:anaesthesia:write";
}

public sealed record BeginAnaesthesiaCommand(Guid AnaesthesiaRecordId, string? MonitoringUsed)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:anaesthesia:write";
}

public sealed record LogAnaesthesiaEventCommand(
    Guid AnaesthesiaRecordId,
    AnaesthesiaEventType EventType,
    DateTimeOffset OccurredAt,
    string Description,
    Guid? MedicationDefinitionId = null,
    string? Dose = null,
    string? Route = null,
    int? HeartRate = null,
    int? SystolicBloodPressure = null,
    int? DiastolicBloodPressure = null,
    decimal? OxygenSaturation = null,
    decimal? DoseValue = null,
    Guid? DoseUnitItemId = null,
    Guid? RouteItemId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:anaesthesia:write";
}

public sealed record CompleteAnaesthesiaCommand(
    Guid AnaesthesiaRecordId,
    string? RecoveryNotes,
    int? AldreteScore,
    string? PostAnaestheticInstructions) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:anaesthesia:write";
}
