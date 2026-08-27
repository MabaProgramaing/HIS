namespace GreenLand.Domain.Entities.Hr;

/// <summary>Lifecycle of a <see cref="WorkAuthorization"/> record (spec §190). <see cref="Renewed"/> is
/// what a prior version's status becomes once superseded by a renewal -- unlike <see cref="Credential"/>'s
/// verification status (which has no "this was renewed" state and instead leaves the prior row's status
/// untouched), a work authorization's own status is the honest record of what actually happened to it.</summary>
public enum WorkAuthorizationStatus
{
    Active = 1,
    Expired = 2,
    Renewed = 3,
    Revoked = 4
}
