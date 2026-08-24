namespace GreenLand.Application.Features.Hr.PreEmployment.DTOs;

public sealed record PreEmploymentCheckDto(
    Guid Id, Guid ApplicationId, string CheckType, string Status, Guid? VerifiedByEmployeeId, string? VerifiedByEmployeeName,
    DateTimeOffset? VerifiedAt, string? Notes);
