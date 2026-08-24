using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.UpdateCredential;

public sealed record UpdateCredentialCommand(
    Guid Id,
    CredentialCategory Category,
    string CredentialNumber,
    string IssuingAuthority,
    string? IssuingCountry,
    DateOnly? IssueDate,
    DateOnly? ExpiryDate,
    string? Notes,
    string? Restrictions) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:write";
}
