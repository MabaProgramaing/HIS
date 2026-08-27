using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FiscalYears.Commands.CreateFiscalYear;

public sealed record CreateFiscalYearCommand(string Code, string Name, DateOnly StartDate, DateOnly EndDate)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:fiscal-years:write";
}
