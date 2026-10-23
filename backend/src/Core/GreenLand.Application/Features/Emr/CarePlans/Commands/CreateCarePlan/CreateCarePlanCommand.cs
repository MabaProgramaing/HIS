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
    DateOnly? PlannedDate,
    DateOnly? ReviewDate,
    // Last, with a default, so every existing positional caller keeps compiling.
    Guid? ResponsibleTeamItemId = null,
    // A measured goal on a standardized outcome instrument (e.g. Berg 45 by a date); none when the code is null.
    string? OutcomeInstrumentCode = null,
    decimal? OutcomeTargetScore = null,
    DateOnly? OutcomeTargetDate = null) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:care-plans:write";
}
