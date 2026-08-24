namespace GreenLand.Application.Features.Hr.Interviews.DTOs;

public sealed record InterviewPanelMemberDto(
    Guid Id, Guid InterviewId, Guid EmployeeId, string EmployeeName, bool IsLead, bool ConflictOfInterestDeclared, string? ConflictOfInterestNotes);

public sealed record InterviewScorecardDto(
    Guid Id, Guid InterviewId, Guid EmployeeId, string EmployeeName, int? TechnicalScore, int? BehavioralScore, int? ClinicalScore,
    int? OverallScore, string? Comments, string Recommendation, DateTimeOffset SubmittedAt);

public sealed record InterviewDto(
    Guid Id,
    Guid ApplicationId,
    string InterviewType,
    DateTimeOffset ScheduledAt,
    int DurationMinutes,
    string? Location,
    string? VideoLink,
    string Status,
    string? Notes,
    DateTimeOffset CreatedAt,
    List<InterviewPanelMemberDto> PanelMembers,
    List<InterviewScorecardDto> Scorecards);
