using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Emr.Patients.Queries.FindDuplicateCandidates;

public sealed record DuplicateCandidateDto(
    Guid PatientId,
    string Mrn,
    string FullName,
    DateOnly DateOfBirth,
    string? NationalId,
    string? PhoneNumber,
    decimal Score,
    IReadOnlyList<string> MatchedOn);

/// <summary>
/// Duplicate-candidate probe (spec §3): either check an existing patient (<see cref="PatientId"/>)
/// or probe pre-registration fields. Physical merge is a separate governed workflow — this only
/// detects and scores.
/// </summary>
public sealed record FindDuplicateCandidatesQuery(
    Guid? PatientId = null,
    string? NationalId = null,
    string? PassportNumber = null,
    string? FirstName = null,
    string? LastName = null,
    DateOnly? DateOfBirth = null,
    string? PhoneNumber = null) : IQuery<Result<IReadOnlyList<DuplicateCandidateDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:patients:read";
}
