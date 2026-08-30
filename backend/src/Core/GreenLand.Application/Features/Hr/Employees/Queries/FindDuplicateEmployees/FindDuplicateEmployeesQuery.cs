using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Employees.Queries.FindDuplicateEmployees;

public sealed record DuplicateEmployeeDto(
    Guid EmployeeId,
    string EmployeeNumber,
    string FullName,
    DateOnly DateOfBirth,
    string? NationalId,
    string? PhoneNumber,
    decimal Score,
    IReadOnlyList<string> MatchedOn);

/// <summary>
/// Duplicate-employee probe (spec §50), mirroring EMR's own <c>Emr.Patients.FindDuplicateCandidates</c>
/// and HR's own <c>Candidates.FindDuplicateCandidates</c>: either check an existing employee
/// (<see cref="EmployeeId"/>) or probe pre-hire fields. Detects and scores only -- no merge/block
/// behavior, the same precedent both prior implementations establish.
/// </summary>
public sealed record FindDuplicateEmployeesQuery(
    Guid? EmployeeId = null,
    string? NationalId = null,
    string? PassportNumber = null,
    string? FirstName = null,
    string? LastName = null,
    DateOnly? DateOfBirth = null,
    string? PhoneNumber = null,
    string? Email = null) : IQuery<Result<IReadOnlyList<DuplicateEmployeeDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:employees:read";
}
