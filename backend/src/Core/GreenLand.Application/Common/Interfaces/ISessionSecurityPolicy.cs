namespace GreenLand.Application.Common.Interfaces;

/// <summary>Session-level idle/absolute timeout policy, independent of the sliding refresh-token expiry (Jwt:RefreshTokenExpiryDays).</summary>
public interface ISessionSecurityPolicy
{
    TimeSpan IdleTimeout { get; }

    TimeSpan AbsoluteTimeout { get; }
}
