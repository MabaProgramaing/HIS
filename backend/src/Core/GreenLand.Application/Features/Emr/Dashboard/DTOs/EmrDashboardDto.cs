namespace GreenLand.Application.Features.Emr.Dashboard.DTOs;

public sealed record EmrDashboardDto(
    int TotalActivePatients,
    int EncountersInProgress,
    int EncountersStartedToday,
    int UnacknowledgedCriticalLabs,
    int ActiveClinicalAlerts,
    int PendingReferrals);
