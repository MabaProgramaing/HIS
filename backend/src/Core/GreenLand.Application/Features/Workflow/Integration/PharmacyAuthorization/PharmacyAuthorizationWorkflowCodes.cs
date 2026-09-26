using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Features.Workflow.Integration.PharmacyAuthorization;

/// <summary>
/// The pharmacy authorization contract (spec §3.2, §3.3, §6; HIS-085): the stable codes pharmacy and
/// the shared workflow platform agree on.
///
/// Four definitions rather than one with a branch, because they are four different committees'
/// business: a non-formulary request for one patient is decided by a clinical pharmacist or a duty
/// consultant within the hour, and a formulary change is decided by a committee that meets monthly.
/// Routing them through one definition would force one escalation ladder onto both.
///
/// The definitions themselves are the platform admin's to configure (out of this task's scope); what
/// is fixed here is what pharmacy will look for and the context it will send.
/// </summary>
public static class PharmacyAuthorizationWorkflowCodes
{
    public const string SourceModule = "pharmacy";

    public const string EntityType = "PharmacyAuthorizationRequest";

    /// <summary>A medicine that is not on the formulary, for one patient.</summary>
    public const string NonFormularyDefinitionCode = "pharmacy-non-formulary-request";

    /// <summary>Authorization to use a restricted formulary medicine.</summary>
    public const string RestrictedDefinitionCode = "pharmacy-restricted-medication-authorization";

    /// <summary>A change to the formulary itself.</summary>
    public const string FormularyChangeDefinitionCode = "pharmacy-formulary-change-request";

    /// <summary>The review of an override that has already been taken (spec §6).</summary>
    public const string EmergencyOverrideDefinitionCode = "pharmacy-emergency-override-review";

    public const string NonFormularyProcessCode = "PHARMACY_NON_FORMULARY_REQUEST";
    public const string RestrictedProcessCode = "PHARMACY_RESTRICTED_MEDICATION_AUTHORIZATION";
    public const string FormularyChangeProcessCode = "PHARMACY_FORMULARY_CHANGE_REQUEST";
    public const string EmergencyOverrideProcessCode = "PHARMACY_EMERGENCY_OVERRIDE_REVIEW";

    public static string DefinitionCodeFor(PharmacyAuthorizationKind kind) => kind switch
    {
        PharmacyAuthorizationKind.NonFormulary => NonFormularyDefinitionCode,
        PharmacyAuthorizationKind.RestrictedMedication => RestrictedDefinitionCode,
        PharmacyAuthorizationKind.FormularyChange => FormularyChangeDefinitionCode,
        PharmacyAuthorizationKind.EmergencyOverride => EmergencyOverrideDefinitionCode,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No workflow definition for that authorization kind."),
    };

    public static string ProcessCodeFor(PharmacyAuthorizationKind kind) => kind switch
    {
        PharmacyAuthorizationKind.NonFormulary => NonFormularyProcessCode,
        PharmacyAuthorizationKind.RestrictedMedication => RestrictedProcessCode,
        PharmacyAuthorizationKind.FormularyChange => FormularyChangeProcessCode,
        PharmacyAuthorizationKind.EmergencyOverride => EmergencyOverrideProcessCode,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No process code for that authorization kind."),
    };

    /// <summary>Every definition code pharmacy raises, for the outcome handler's filter and for tests.</summary>
    public static readonly IReadOnlyList<string> AllDefinitionCodes =
    [
        NonFormularyDefinitionCode,
        RestrictedDefinitionCode,
        FormularyChangeDefinitionCode,
        EmergencyOverrideDefinitionCode,
    ];

    /// <summary>
    /// The inbox key an outcome is recorded under (spec §40.2, §4.2). Keyed on the instance and the
    /// task, so a re-delivered completion applies once however many times the platform sends it.
    /// </summary>
    public static string InboxKey(Guid workflowInstanceId, Guid? workflowTaskId) =>
        $"workflow:{workflowInstanceId:N}:{workflowTaskId?.ToString("N") ?? "instance"}";

    public const string InboxSource = "workflow";

    public const string InboxMessageType = "PharmacyAuthorizationOutcome";
}
