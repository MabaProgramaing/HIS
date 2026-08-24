using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.CreateSalaryBand;

public sealed record CreateSalaryBandCommand(Guid JobGradeId, Guid? FacilityId, decimal MinSalary, decimal MidSalary, decimal MaxSalary)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:salary-structures:write";
}
