namespace GreenLand.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }

    /// <summary>The Session (RefreshToken.FamilyId) this access token was issued under — carried as the JWT's "sid" claim, used to compute "is this the current session" server-side.</summary>
    Guid? SessionId { get; }

    string? Username { get; }

    bool IsAuthenticated { get; }

    IReadOnlyCollection<string> Permissions { get; }

    bool HasPermission(string permissionCode);
}
