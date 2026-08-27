using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FiscalYears.Commands.CloseFiscalYear;

public sealed record CloseFiscalYearCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:fiscal-years:write";
}
