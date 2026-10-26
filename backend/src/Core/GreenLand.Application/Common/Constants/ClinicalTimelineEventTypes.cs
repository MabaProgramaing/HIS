namespace GreenLand.Application.Common.Constants;

/// <summary>
/// Event-type vocabulary for ClinicalTimelineEvent rows, dot-separated like AuditEventTypes.
/// Written only by domain-event handlers (see Features/Emr/*/EventHandlers) — never by a
/// command directly.
/// </summary>
public static class ClinicalTimelineEventTypes
{
    public const string PatientRegistered = "emr.patient.registered";
    public const string PatientDemographicsUpdated = "emr.patient.demographics_updated";
    public const string EncounterOpened = "emr.encounter.opened";
    public const string EncounterCompleted = "emr.encounter.completed";
    public const string EncounterCancelled = "emr.encounter.cancelled";
    public const string EncounterTransferred = "emr.encounter.transferred";
    public const string ProblemIdentified = "emr.problem.identified";
    public const string ProblemStatusChanged = "emr.problem.status_changed";
    public const string DiagnosisRecorded = "emr.diagnosis.recorded";
    public const string DiagnosisStatusChanged = "emr.diagnosis.status_changed";
    public const string AnatomicalFindingRecorded = "emr.anatomical_finding.recorded";
    public const string AnatomicalFindingStatusChanged = "emr.anatomical_finding.status_changed";
    public const string ClinicalNoteSigned = "emr.clinical_note.signed";
    public const string ClinicalNoteAmended = "emr.clinical_note.amended";
    public const string AllergyRecorded = "emr.allergy.recorded";
    public const string AllergyStatusChanged = "emr.allergy.status_changed";
    public const string VitalSignsRecorded = "emr.vital_signs.recorded";
    public const string AssessmentRecorded = "emr.assessment.recorded";
    public const string OrderPlaced = "emr.order.placed";
    public const string OrderStatusChanged = "emr.order.status_changed";
    public const string LaboratoryResultRecorded = "emr.laboratory_result.recorded";
    public const string CriticalLabResultAcknowledged = "emr.laboratory_result.critical_acknowledged";
    public const string ImagingStudyRecorded = "emr.imaging_study.recorded";
    public const string ImagingStudyReported = "emr.imaging_study.reported";
    public const string PathologyReportRecorded = "emr.pathology_report.recorded";
    public const string PathologyReportAmended = "emr.pathology_report.amended";
    public const string MedicationPrescribed = "emr.medication.prescribed";
    public const string MedicationStatusChanged = "emr.medication.status_changed";
    public const string MedicationReconciliationPerformed = "emr.medication.reconciliation_performed";
    public const string CarePlanCreated = "emr.care_plan.created";
    public const string CarePlanClosed = "emr.care_plan.closed";
    public const string IntakeOutputRecorded = "emr.intake_output.recorded";
    public const string WoundAssessmentRecorded = "emr.wound_assessment.recorded";
    public const string OutcomeMeasureRecorded = "emr.outcome_measure.recorded";
    public const string PhysiotherapyAssessmentFinalized = "emr.physio_assessment.finalized";
    public const string PastMedicalHistoryAdded = "emr.past_medical_history.added";
    public const string FamilyHistoryAdded = "emr.family_history.added";
    public const string SocialHistoryAdded = "emr.social_history.added";
    public const string ReferralCreated = "emr.referral.created";
    public const string ReferralStatusChanged = "emr.referral.status_changed";
    public const string ConsultationRequested = "emr.consultation.requested";
    public const string ConsultationStatusChanged = "emr.consultation.status_changed";
    public const string DocumentUploaded = "emr.document.uploaded";
    public const string DocumentVerified = "emr.document.verified";
    public const string PregnancyRecordCreated = "emr.pregnancy_record.created";
    public const string PregnancyRecordConcluded = "emr.pregnancy_record.concluded";
    public const string ClinicalAlertRaised = "emr.clinical_alert.raised";
    public const string ClinicalAlertResponded = "emr.clinical_alert.responded";
    public const string PatientConfidentialityChanged = "emr.patient.confidentiality_changed";
    public const string PatientAdmitted = "emr.admission.admitted";
    public const string PatientTransferred = "emr.admission.transferred";
    public const string PatientDischarged = "emr.admission.discharged";
    public const string MedicationAdministrationRecorded = "emr.medication.administration_recorded";
    public const string ProcedureRecorded = "emr.procedure.recorded";
    public const string ImmunizationRecorded = "emr.immunization.recorded";
    public const string TriageRecorded = "emr.triage.recorded";
    public const string DischargeSummaryFinalized = "emr.discharge_summary.finalized";
}
