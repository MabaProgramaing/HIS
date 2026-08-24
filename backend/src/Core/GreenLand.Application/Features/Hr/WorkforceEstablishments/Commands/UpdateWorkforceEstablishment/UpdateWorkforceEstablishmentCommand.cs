using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Commands.UpdateWorkforceEstablishment;

public sealed record UpdateWorkforceEstablishmentCommand(
    Guid Id,
    int ApprovedHeadcount,
    DateOnly EffectiveFrom,
    decimal? BudgetedSalaryTotal,
    DateOnly? EffectiveTo) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-establishments:write";
}
