using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.UpdateSalaryBand;

public sealed record UpdateSalaryBandCommand(Guid Id, decimal MinSalary, decimal MidSalary, decimal MaxSalary) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:salary-structures:write";
}
