using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.CreateCredential;

public sealed record CreateCredentialCommand(
    Guid EmployeeId,
    CredentialCategory Category,
    string CredentialNumber,
    string IssuingAuthority,
    string? IssuingCountry,
    DateOnly? IssueDate,
    DateOnly? ExpiryDate,
    string? Notes,
    string? Restrictions) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:write";
}
