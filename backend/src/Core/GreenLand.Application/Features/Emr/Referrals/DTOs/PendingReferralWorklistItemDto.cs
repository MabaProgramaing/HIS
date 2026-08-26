namespace GreenLand.Application.Features.Emr.Referrals.DTOs;

public sealed record PendingReferralWorklistItemDto(
    Guid Id,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    string Specialty,
    string Reason,
    string Urgency,
    string Direction,
    DateTimeOffset ReferredAt);
