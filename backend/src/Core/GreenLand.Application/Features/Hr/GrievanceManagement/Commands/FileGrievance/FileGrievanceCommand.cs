using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.GrievanceManagement.Commands.FileGrievance;

public sealed record FileGrievanceCommand(
    Guid? EmployeeId,
    bool IsAnonymous,
    Guid? AgainstEmployeeId,
    GrievanceCategory Category,
    string Description,
    DateOnly FiledDate,
    ConfidentialityLevel ConfidentialityLevel) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:grievances:write";
}
