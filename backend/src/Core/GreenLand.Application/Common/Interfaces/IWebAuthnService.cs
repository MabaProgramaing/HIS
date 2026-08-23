namespace GreenLand.Application.Common.Interfaces;

public sealed record WebAuthnRegistrationResult(byte[] CredentialId, byte[] PublicKey, long SignCount);

public sealed record WebAuthnAssertionResult(byte[] CredentialId, long SignCount);

/// <summary>
/// Wraps the WebAuthn (passkey) registration/authentication ceremonies. Options and raw browser
/// responses cross this boundary as JSON strings -- the Application layer never touches the
/// third-party Fido2 library types directly, matching how ITotpService keeps RFC 6238 out of here.
/// </summary>
public interface IWebAuthnService
{
    string BeginRegistration(Guid userId, string username, string displayName, IReadOnlyList<byte[]> excludeCredentialIds);

    Task<WebAuthnRegistrationResult> CompleteRegistrationAsync(
        string optionsJson, string attestationResponseJson, CancellationToken cancellationToken = default);

    string BeginAssertion(IReadOnlyList<byte[]> allowedCredentialIds);

    Task<WebAuthnAssertionResult> CompleteAssertionAsync(
        string optionsJson, string assertionResponseJson, byte[] storedPublicKey, long storedSignCount,
        CancellationToken cancellationToken = default);
}
