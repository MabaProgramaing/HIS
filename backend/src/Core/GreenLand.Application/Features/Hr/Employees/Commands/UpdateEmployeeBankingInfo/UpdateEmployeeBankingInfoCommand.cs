using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeeBankingInfo;

public sealed record UpdateEmployeeBankingInfoCommand(Guid Id, string? BankName, string? BankAccountNumber, string? Iban)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:employees:write";

    public string EntityName => "Employee";

    public string? EntityId => Id.ToString();
}
