using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Credentials.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Credentials.Queries.ListCredentials;

public sealed record ListCredentialsQuery(
    Guid? EmployeeId = null,
    CredentialCategory? Category = null,
    CredentialVerificationStatus? Status = null,
    bool CurrentVersionOnly = true,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<CredentialDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:read";
}
