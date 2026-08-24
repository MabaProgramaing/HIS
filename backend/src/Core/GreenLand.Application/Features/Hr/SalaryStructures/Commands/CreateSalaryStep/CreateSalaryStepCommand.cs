using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.CreateSalaryStep;

public sealed record CreateSalaryStepCommand(Guid SalaryBandId, int StepNumber, decimal Amount) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:salary-structures:write";
}
