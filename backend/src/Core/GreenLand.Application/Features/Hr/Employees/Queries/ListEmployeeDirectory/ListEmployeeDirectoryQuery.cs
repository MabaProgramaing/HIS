using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Employees.Queries.ListEmployeeDirectory;

public sealed record EmployeeDirectoryEntryDto(Guid Id, string EmployeeNumber, string FullName);

/// <summary>A minimal name/number picker (no position, contact, or salary/PII data) for pickers like the
/// workflow delegate selector on the My Approvals page -- gated on <c>hr:workflows:access</c> itself rather
/// than <c>hr:employees:read</c>, since every employee/manager who can reach My Approvals should be able to
/// name a delegate without also being granted the full employee directory.</summary>
public sealed record ListEmployeeDirectoryQuery : IQuery<Result<IReadOnlyList<EmployeeDirectoryEntryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:workflows:access";
}
