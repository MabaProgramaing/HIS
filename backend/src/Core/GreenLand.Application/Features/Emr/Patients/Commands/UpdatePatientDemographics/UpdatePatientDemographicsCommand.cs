using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Patients.Commands.UpdatePatientDemographics;

public sealed record UpdatePatientDemographicsCommand(
    Guid Id,
    string FirstName,
    string LastName,
    string? MiddleName,
    BiologicalSex BiologicalSex,
    string? Gender,
    BloodType BloodType,
    string? PhoneNumber,
    string? Email,
    string? AddressLine,
    string? City,
    string? NationalId,
    // Optional so older clients that never sent it leave the stored date untouched.
    DateOnly? DateOfBirth = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:patients:write";
}
