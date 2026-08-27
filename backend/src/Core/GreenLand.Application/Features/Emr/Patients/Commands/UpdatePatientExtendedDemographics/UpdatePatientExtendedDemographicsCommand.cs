using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Patients.Commands.UpdatePatientExtendedDemographics;

/// <summary>Spec §2 extended identification/contact/demographics incl. emergency contact and guardian.</summary>
public sealed record UpdatePatientExtendedDemographicsCommand(
    Guid PatientId,
    string? PassportNumber,
    string? ExternalIdentifiers,
    string? ArabicName,
    Guid? MaritalStatusItemId,
    Guid? NationalityItemId,
    Guid? PreferredLanguageItemId,
    Guid? OccupationItemId,
    Guid? CityItemId,
    string? SecondaryPhoneNumber,
    string? Country,
    string? EmergencyContactName,
    Guid? EmergencyContactRelationItemId,
    string? EmergencyContactRelation,
    string? EmergencyContactPhone,
    string? GuardianName,
    Guid? GuardianRelationItemId,
    string? GuardianRelation,
    string? GuardianPhone,
    string? GuardianAuthorizationInfo) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "emr:patients:write";
}
