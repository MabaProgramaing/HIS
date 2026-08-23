using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Employees.Commands.HireEmployee;

public sealed record HireEmployeeCommand(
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
    string? Country) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:employees:write";
}
