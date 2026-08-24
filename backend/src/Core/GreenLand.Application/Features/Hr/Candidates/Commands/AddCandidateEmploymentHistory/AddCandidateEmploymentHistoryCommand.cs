using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.AddCandidateEmploymentHistory;

public sealed record AddCandidateEmploymentHistoryCommand(
    Guid CandidateId, string EmployerName, string JobTitle, DateOnly StartDate, DateOnly? EndDate, bool IsCurrent, string? Responsibilities)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:candidates:write";
}
