using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.UpdateSalaryStepAmount;

public sealed record UpdateSalaryStepAmountCommand(Guid Id, decimal Amount) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:salary-structures:write";
}
