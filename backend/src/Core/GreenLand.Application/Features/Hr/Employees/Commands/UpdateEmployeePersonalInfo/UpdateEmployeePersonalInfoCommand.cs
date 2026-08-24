using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeePersonalInfo;

public sealed record UpdateEmployeePersonalInfoCommand(
    Guid Id,
    string FirstName,
    string LastName,
    string? MiddleName,
    Gender Gender,
    DateOnly DateOfBirth,
    string? ArabicFullName,
    string? PreferredName,
    string? Nationality,
    string? NationalId,
    string? PassportNumber,
    string? MaritalStatus) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:employees:write";
}
