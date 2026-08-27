namespace GreenLand.Application.Features.Hr.Committees.DTOs;

public sealed record CommitteeDecisionDto(
    Guid Id,
    Guid CommitteeMeetingId,
    string CaseReferenceType,
    Guid CaseReferenceId,
    string DecisionSummary,
    string DecisionOutcome,
    DateTimeOffset DecidedAt,
    Guid RecordedByEmployeeId,
    string RecordedByEmployeeName);
