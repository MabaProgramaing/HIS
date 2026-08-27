using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Problems.Commands.AddProblem;

public sealed record AddProblemCommand(
    Guid PatientId,
    string? Description,
    ProblemChronicity Chronicity,
    ProblemCertainty Certainty,
    Guid? EncounterId,
    string? CodeSystem,
    string? Code,
    string? CodeDisplay,
    DateOnly? OnsetDate,
    string? Notes,
    Guid? DiagnosisDefinitionId = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:problems:write";
}
