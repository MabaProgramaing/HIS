namespace GreenLand.Application.Features.Hr.Committees.DTOs;

public sealed record CommitteeDto(Guid Id, string Name, string? Description, bool IsActive, DateTimeOffset CreatedAt);

public sealed record CommitteeMemberDto(
    Guid Id, Guid CommitteeId, Guid EmployeeId, string EmployeeName, string Role, bool IsActive, DateTimeOffset CreatedAt);

public sealed record CommitteeDetailDto(CommitteeDto Committee, IReadOnlyList<CommitteeMemberDto> Members);
