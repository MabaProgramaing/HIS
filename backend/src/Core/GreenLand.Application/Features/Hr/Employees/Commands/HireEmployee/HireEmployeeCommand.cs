using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Employees.Commands.HireEmployee;

/// <summary><paramref name="EmployeeNumber"/> is optional (spec §129 "Numbering Sequences") -- when
/// null/empty, <see cref="HireEmployeeCommandHandler"/> auto-generates one via
/// <see cref="NumberingSequences.NumberingSequenceResolver"/> scoped to the hired position's facility (falling
/// back to a company-wide sequence). Supplying an explicit value is used as-is, preserving every existing
/// caller's behavior unchanged.</summary>
public sealed record HireEmployeeCommand(
    string? EmployeeNumber,
    string FirstName,
    string LastName,
    string? MiddleName,
    Gender Gender,
    DateOnly DateOfBirth,
    DateOnly HireDate,
    EmployeeType EmployeeType,
    Guid PositionId,
    decimal Fte,
    Guid? ManagerId,
    string? ArabicFullName,
    string? PreferredName,
    string? Nationality,
    string? NationalId,
    string? PassportNumber,
    string? MaritalStatus,
    string? PhoneNumber,
    string? MobileNumber,
    string? PersonalEmail,
    string? WorkEmail,
    string? AddressLine,
    string? City,
    string? Country) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:employees:write";
}
