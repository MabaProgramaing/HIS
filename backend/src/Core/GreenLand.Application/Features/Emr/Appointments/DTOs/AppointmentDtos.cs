namespace GreenLand.Application.Features.Emr.Appointments.DTOs;

public sealed record ClinicScheduleDto(
    Guid Id,
    Guid ProviderId,
    string ProviderName,
    Guid DepartmentItemId,
    string Department,
    string DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    int SlotMinutes,
    string TimeZoneId,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive);

/// <summary>One bookable slot of a provider's day; <c>IsAvailable</c> is false once taken or past.</summary>
public sealed record AppointmentSlotDto(
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    Guid ClinicScheduleId,
    Guid DepartmentItemId,
    string Department,
    bool IsAvailable,
    bool IsPast);

public sealed record AppointmentDto(
    Guid Id,
    Guid PatientId,
    string PatientName,
    string PatientMrn,
    string? PatientPhone,
    Guid ProviderId,
    string ProviderName,
    Guid DepartmentItemId,
    string Department,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    DateOnly ClinicDate,
    Guid? ReasonItemId,
    string? Reason,
    string? Notes,
    string Status,
    int? QueueNumber,
    DateTimeOffset? CheckedInAt,
    Guid? EncounterId,
    string? CancellationReason,
    AppointmentReminderSummaryDto? LastReminder = null,
    string? BillingStatus = null);

/// <summary>The latest message to the patient about an appointment, as the board's bell shows it.</summary>
public sealed record AppointmentReminderSummaryDto(string Kind, string Channel, string Status, DateTimeOffset AttemptedAt, string? Detail);
