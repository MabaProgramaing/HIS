using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Commands.CreateWorkforceEstablishment;

public sealed record CreateWorkforceEstablishmentCommand(
    Guid FacilityId,
    Guid OrgUnitId,
    Guid JobId,
    int ApprovedHeadcount,
    DateOnly EffectiveFrom,
    decimal? BudgetedSalaryTotal,
    DateOnly? EffectiveTo) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-establishments:write";
}
