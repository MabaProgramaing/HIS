using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Candidates.Queries.FindDuplicateCandidates;

public sealed record DuplicateCandidateDto(
    Guid CandidateId,
    string CandidateNumber,
    string FullName,
    DateOnly? DateOfBirth,
    string? NationalId,
    string? Phone,
    decimal Score,
    IReadOnlyList<string> MatchedOn);

/// <summary>
/// Duplicate-candidate probe (spec §50), mirroring EMR's own <c>Emr.Patients.FindDuplicateCandidates</c>
/// exactly: either check an existing candidate (<see cref="CandidateId"/>) or probe pre-registration
/// fields. Detects and scores only -- no merge/block behavior, same as the EMR precedent.
/// </summary>
public sealed record FindDuplicateCandidatesQuery(
    Guid? CandidateId = null,
    string? NationalId = null,
    string? PassportNumber = null,
    string? FirstName = null,
    string? LastName = null,
    DateOnly? DateOfBirth = null,
    string? Phone = null,
    string? Email = null) : IQuery<Result<IReadOnlyList<DuplicateCandidateDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:candidates:read";
}
