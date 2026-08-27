using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FiscalPeriods.Commands.SoftCloseFiscalPeriod;

public sealed record SoftCloseFiscalPeriodCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:fiscal-periods:write";
}
