using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Candidates.Commands.AddCandidateEducation;

public sealed record AddCandidateEducationCommand(
    Guid CandidateId, string Institution, string Degree, string? FieldOfStudy, int? StartYear, int? EndYear, string? GradeOrGpa)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:candidates:write";
}
