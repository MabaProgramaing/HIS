namespace GreenLand.Application.Common.Constants;

public static class CacheKeys
{
    private const string MfaChallengePrefix = "mfa-challenge:";

    public static string MfaChallenge(string token) => $"{MfaChallengePrefix}{token}";
}
