namespace GreenLand.Application.Common.Constants;

public static class GreenLandClaimTypes
{
    public const string Permission = "permission";

    /// <summary>OIDC-style session-id claim — the Session (RefreshToken.FamilyId) this access token was issued under.</summary>
    public const string SessionId = "sid";
}
