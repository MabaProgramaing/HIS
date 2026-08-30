using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.CarePlans.Commands.CreateCarePlan;

public sealed record CreateCarePlanCommand(
    Guid PatientId,
    string ProblemDescription,
    string Goal,
    string Intervention,
    Guid? EncounterId,
    string? Target,
    Guid? ResponsiblePersonId,
    string? ResponsibleTeam,
    Guid? ResponsibleTeamItemId,
    DateOnly? PlannedDate,
    DateOnly? ReviewDate) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:care-plans:write";
}
