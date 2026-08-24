using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Application.Features.Emr.Patients.Commands.CreatePatient;

public sealed record CreatePatientCommand(
    string FirstName,
    string LastName,
    string? MiddleName,
    DateOnly DateOfBirth,
    BiologicalSex BiologicalSex,
    string? Gender,
    BloodType BloodType,
    string? PhoneNumber,
    string? Email,
    string? AddressLine,
    string? City,
    string? NationalId,
    PatientConfidentialityLevel ConfidentialityLevel = PatientConfidentialityLevel.Normal) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "emr:patients:write";
}
