using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FiscalYears.Commands.LockFiscalYear;

public sealed record LockFiscalYearCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:fiscal-years:write";
}
