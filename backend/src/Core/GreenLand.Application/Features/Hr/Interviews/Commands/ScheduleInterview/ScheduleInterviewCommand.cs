using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Interviews.Commands.ScheduleInterview;

public sealed record PanelMemberInput(Guid EmployeeId, bool IsLead, bool ConflictOfInterestDeclared, string? ConflictOfInterestNotes);

public sealed record ScheduleInterviewCommand(
    Guid ApplicationId,
    InterviewType InterviewType,
    DateTimeOffset ScheduledAt,
    int DurationMinutes,
    string? Location,
    string? VideoLink,
    string? Notes,
    List<PanelMemberInput> PanelMembers) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:interviews:write";
}
