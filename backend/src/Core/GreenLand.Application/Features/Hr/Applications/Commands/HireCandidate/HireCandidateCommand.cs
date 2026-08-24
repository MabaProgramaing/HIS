using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Applications.Commands.HireCandidate;

/// <summary>Converts a candidate with an accepted offer into a real <see cref="Employee"/> -- the closing step of the recruitment pipeline that hands off into the Employee Core (spec §7-9) and Employment Lifecycle (Contract/Onboarding/Probation) modules already built.</summary>
public sealed record HireCandidateCommand(
    Guid ApplicationId,
    string EmployeeNumber,
    EmployeeType EmployeeType,
    DateOnly HireDate,
    decimal Fte,
    Guid? ManagerId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:applications:write";
}
