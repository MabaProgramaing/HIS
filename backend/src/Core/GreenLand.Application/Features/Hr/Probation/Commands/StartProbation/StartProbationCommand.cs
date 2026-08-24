using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Probation.Commands.StartProbation;

public sealed record StartProbationCommand(Guid EmployeeId, Guid? ContractId, DateOnly StartDate, int PeriodMonths)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:probation:write";
}
