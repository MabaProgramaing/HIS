using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Commands.SetPayrollAccountMappingActive;

public sealed record SetPayrollAccountMappingActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-accounting:write";
}
