namespace GreenLand.Application.Features.Hr.Applications.DTOs;

public sealed record JobApplicationDto(
    Guid Id,
    string ApplicationNumber,
    Guid CandidateId,
    string CandidateName,
    string CandidateNumber,
    Guid RequisitionId,
    string RequisitionNumber,
    string Stage,
    DateTimeOffset AppliedAt,
    DateTimeOffset StageEnteredAt,
    DateTimeOffset? RejectedAt,
    string? RejectionReason,
    Guid? HiredEmployeeId,
    bool IsActive,
    DateTimeOffset CreatedAt);
