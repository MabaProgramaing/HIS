using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Commands.CreatePayrollAccountMapping;

public sealed record CreatePayrollAccountMappingCommand(
    PayrollComponentType? ComponentType, Guid? PayrollComponentId, Guid? CostCenterId, string AccountCode, string AccountName)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-accounting:write";
}
