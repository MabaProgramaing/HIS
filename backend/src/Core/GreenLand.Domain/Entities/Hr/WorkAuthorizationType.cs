namespace GreenLand.Domain.Entities.Hr;

/// <summary>The kind of legal work authorization a <see cref="WorkAuthorization"/> record tracks for an
/// international employee (spec §190). "Sponsorship" from the spec's list is a relationship/field
/// (<see cref="WorkAuthorization.SponsorName"/>), not a distinct authorization type.</summary>
public enum WorkAuthorizationType
{
    Visa = 1,
    WorkPermit = 2,
    ResidencyPermit = 3
}
