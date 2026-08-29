using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Competencies.Commands.RecordCompetencyAssessment;

public sealed record RecordCompetencyAssessmentCommand(
    Guid EmployeeId, Guid CompetencyId, Guid AssessorId, DateOnly AssessmentDate, string? AssessmentMethod,
    decimal? Score, CompetencyAssessmentResult Result, CompetencyLevel Level, string? Evidence, DateOnly? ExpiryDate,
    DateOnly? ReassessmentDate)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:competencies:write";
}
