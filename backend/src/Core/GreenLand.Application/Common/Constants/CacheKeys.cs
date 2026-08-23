namespace GreenLand.Application.Common.Constants;

public static class CacheKeys
{
    private const string MfaChallengePrefix = "mfa-challenge:";
    private const string PasskeyRegistrationPrefix = "passkey-registration:";
    private const string PasskeyLoginPrefix = "passkey-login:";
    private const string PasswordResetPrefix = "password-reset:";

    public static string MfaChallenge(string token) => $"{MfaChallengePrefix}{token}";

    public static string PasskeyRegistration(Guid userId) => $"{PasskeyRegistrationPrefix}{userId}";

    public static string PasskeyLogin(string challengeToken) => $"{PasskeyLoginPrefix}{challengeToken}";

    public static string PasswordReset(string token) => $"{PasswordResetPrefix}{token}";
}
