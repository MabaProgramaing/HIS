using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Credentials.Queries.GetEmployeeCredentialCompliance;

public sealed record GetEmployeeCredentialComplianceQuery(Guid EmployeeId) : IQuery<Result<EmployeeCredentialComplianceDto>>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:read";
}

public sealed record EmployeeCredentialComplianceDto(
    Guid EmployeeId, string EmployeeName, string JobCode, List<CredentialComplianceItemDto> RequiredCredentials);

/// <summary><see cref="GapReason"/> is null when <see cref="IsCompliant"/> is true; otherwise
/// <c>"Missing"</c> (never held one) or <c>"Expired"</c> (held one, but it lapsed).</summary>
public sealed record CredentialComplianceItemDto(string CredentialCategory, bool IsCompliant, string? GapReason, DateOnly? HeldCredentialExpiryDate);
