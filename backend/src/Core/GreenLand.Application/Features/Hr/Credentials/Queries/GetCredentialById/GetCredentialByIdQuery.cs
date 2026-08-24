using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Credentials.DTOs;

namespace GreenLand.Application.Features.Hr.Credentials.Queries.GetCredentialById;

public sealed record CredentialDetailDto(CredentialDto Credential, List<CredentialVerificationDto> VerificationHistory);

public sealed record GetCredentialByIdQuery(Guid Id) : IQuery<Result<CredentialDetailDto>>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:read";
}
