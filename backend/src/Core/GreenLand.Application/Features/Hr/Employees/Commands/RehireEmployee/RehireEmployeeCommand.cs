using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Employees.Commands.RehireEmployee;

/// <summary>
/// Rehires a previously-terminated employee (spec §186) as a genuinely new <see cref="Employee"/> row --
/// new <see cref="Employee.HireDate"/>/<see cref="Employee.OriginalHireDate"/>, new position/contract via
/// the normal hire path -- linked back to the previous stint via <see cref="Employee.RehireOfEmployeeId"/>
/// for service-history continuity. Same permission code as an ordinary hire (this fundamentally *is* a
/// hire) rather than a new one.
/// </summary>
public sealed record RehireEmployeeCommand(
    Guid PreviousEmployeeId,
    string EmployeeNumber,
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
    string? Country,
    bool OverrideIneligibility) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:employees:write";
}
