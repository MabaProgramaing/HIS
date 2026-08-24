using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.AdvanceSalaryStep;

/// <summary>
/// The real, callable "Annual Increment / Progression" command spec §59 calls for -- not a scheduled job.
/// Moves the employee's current active contract to the next <see cref="GreenLand.Domain.Entities.Hr.SalaryStep"/>
/// in the same <see cref="GreenLand.Domain.Entities.Hr.SalaryBand"/> by creating and immediately activating
/// a new <see cref="GreenLand.Domain.Entities.Hr.EmploymentContract"/> revision (reusing Phase 2's
/// version/supersede pattern), rather than mutating <see cref="GreenLand.Domain.Entities.Hr.EmploymentContract.BaseSalary"/>
/// in place.
/// </summary>
public sealed record AdvanceSalaryStepCommand(Guid EmployeeId, string NewContractNumber) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:salary-structures:write";
}
