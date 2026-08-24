using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Absences.Commands.ReconcileAbsences;

public sealed record ReconcileAbsencesCommand(Guid EmployeeId, DateOnly DateFrom, DateOnly DateTo)
    : ICommand<Result<int>>, IRequirePermission
{
    public string PermissionCode => "hr:absences:write";
}
