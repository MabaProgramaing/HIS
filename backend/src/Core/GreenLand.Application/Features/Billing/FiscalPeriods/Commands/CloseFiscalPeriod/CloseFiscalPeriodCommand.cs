using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FiscalPeriods.Commands.CloseFiscalPeriod;

public sealed record CloseFiscalPeriodCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:fiscal-periods:write";
}
