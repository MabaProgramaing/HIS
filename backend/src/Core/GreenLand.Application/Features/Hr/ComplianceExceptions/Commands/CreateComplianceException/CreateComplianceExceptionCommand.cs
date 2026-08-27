using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ComplianceExceptions.Commands.CreateComplianceException;

public sealed record CreateComplianceExceptionCommand(
    string Requirement,
    string Reason,
    Guid ApproverEmployeeId,
    string? RiskDescription,
    string? CompensatingControl,
    DateOnly StartDate,
    DateOnly ExpirationDate) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:compliance-exceptions:write";
}
