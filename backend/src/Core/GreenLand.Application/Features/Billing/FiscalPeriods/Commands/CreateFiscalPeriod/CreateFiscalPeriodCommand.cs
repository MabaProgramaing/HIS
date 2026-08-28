using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FiscalPeriods.Commands.CreateFiscalPeriod;

public sealed record CreateFiscalPeriodCommand(Guid FiscalYearId, string Name, DateOnly StartDate, DateOnly EndDate)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:fiscal-periods:write";
}
