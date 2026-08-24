using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Credentials.Commands.RenewCredential;

public sealed record RenewCredentialCommand(
    Guid CredentialId, string CredentialNumber, string IssuingAuthority, string? IssuingCountry,
    DateOnly? IssueDate, DateOnly? ExpiryDate, string? Notes, string? Restrictions) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:write";
}
