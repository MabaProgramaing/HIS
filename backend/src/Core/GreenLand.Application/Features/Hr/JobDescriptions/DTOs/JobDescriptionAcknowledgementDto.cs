namespace GreenLand.Application.Features.Hr.JobDescriptions.DTOs;

public sealed record JobDescriptionAcknowledgementDto(
    Guid Id, Guid JobDescriptionId, Guid EmployeeId, string EmployeeName, string SignedBy, DateTimeOffset AcknowledgedAt);
