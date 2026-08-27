using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ComplianceExceptions.Commands.RevokeComplianceException;

public sealed record RevokeComplianceExceptionCommand(Guid Id, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:compliance-exceptions:write";
}
