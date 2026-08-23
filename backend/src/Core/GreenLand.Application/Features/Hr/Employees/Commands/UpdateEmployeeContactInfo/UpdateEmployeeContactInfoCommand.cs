using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Employees.Commands.UpdateEmployeeContactInfo;

public sealed record UpdateEmployeeContactInfoCommand(
    Guid Id,
    string? PhoneNumber,
    string? MobileNumber,
    string? PersonalEmail,
    string? WorkEmail,
    string? AddressLine,
    string? City,
    string? Country) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:employees:write";
}
