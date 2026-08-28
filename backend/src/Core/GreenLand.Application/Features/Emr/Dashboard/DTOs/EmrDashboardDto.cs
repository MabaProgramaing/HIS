namespace GreenLand.Application.Features.Emr.Dashboard.DTOs;

/// <summary>
/// The counts behind the EMR landing dashboard (Master EMR Spec §12). Every number here is the
/// size of a worklist the user can open -- nothing is a decorative statistic.
/// </summary>
public sealed record EmrDashboardDto(
    int TotalActivePatients,
    int EncountersInProgress,
    int EncountersStartedToday,
    int UnacknowledgedCriticalLabs,
    int ActiveClinicalAlerts,
    int PendingReferrals,
    int CurrentInpatients,
    int PendingConsultations,
    int UnsignedNotes,
    int DraftDischargeSummaries,
    int MedicationsDue,
    int MedicationsOverdue);
