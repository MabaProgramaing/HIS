namespace GreenLand.Application.Features.Emr.ClinicalAlerts.DTOs;

public sealed record ActiveAlertWorklistItemDto(
    Guid Id,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    string AlertType,
    string Severity,
    string Message,
    DateTimeOffset CreatedAt);
