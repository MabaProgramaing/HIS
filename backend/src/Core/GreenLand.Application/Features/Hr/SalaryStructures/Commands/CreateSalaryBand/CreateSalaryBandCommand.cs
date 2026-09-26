using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.CreateSalaryBand;
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

public sealed record CreateSalaryBandCommand(Guid JobGradeId, Guid? FacilityId, decimal MinSalary, decimal MidSalary, decimal MaxSalary)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:salary-structures:write";
}
