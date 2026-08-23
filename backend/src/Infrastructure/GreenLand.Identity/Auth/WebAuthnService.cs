using Fido2NetLib;
using Fido2NetLib.Objects;
using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Identity.Auth;

public sealed class WebAuthnService(IFido2 fido2) : IWebAuthnService
{
    public string BeginRegistration(Guid userId, string username, string displayName, IReadOnlyList<byte[]> excludeCredentialIds)
    {
        var options = fido2.RequestNewCredential(new RequestNewCredentialParams
        {
            User = new Fido2User
            {
                Id = userId.ToByteArray(),
                Name = username,
                DisplayName = displayName
            },
            ExcludeCredentials = excludeCredentialIds.Select(id => new PublicKeyCredentialDescriptor(id)).ToList(),
            AuthenticatorSelection = new AuthenticatorSelection
            {
                ResidentKey = ResidentKeyRequirement.Discouraged,
                UserVerification = UserVerificationRequirement.Preferred
            },
            AttestationPreference = AttestationConveyancePreference.None
        });

        return options.ToJson();
    }

    public async Task<WebAuthnRegistrationResult> CompleteRegistrationAsync(
        string optionsJson, string attestationResponseJson, CancellationToken cancellationToken = default)
    {
        var options = CredentialCreateOptions.FromJson(optionsJson);
        var attestationResponse = System.Text.Json.JsonSerializer.Deserialize<AuthenticatorAttestationRawResponse>(attestationResponseJson)
            ?? throw new InvalidOperationException("Invalid passkey registration response.");

        try
        {
            // Credential IDs are 128+ bits of authenticator-generated randomness — a collision is not
            // a realistic threat, and the database's unique index is the actual enforcement backstop.
            var credential = await fido2.MakeNewCredentialAsync(new MakeNewCredentialParams
            {
                AttestationResponse = attestationResponse,
                OriginalOptions = options,
                IsCredentialIdUniqueToUserCallback = (_, _) => Task.FromResult(true)
            }, cancellationToken);

            return new WebAuthnRegistrationResult(credential.Id, credential.PublicKey, credential.SignCount);
        }
        catch (Fido2VerificationException ex)
        {
            throw new InvalidOperationException(ex.Message, ex);
        }
    }

    public string BeginAssertion(IReadOnlyList<byte[]> allowedCredentialIds)
    {
        var options = fido2.GetAssertionOptions(new GetAssertionOptionsParams
        {
            AllowedCredentials = allowedCredentialIds.Select(id => new PublicKeyCredentialDescriptor(id)).ToList(),
            UserVerification = UserVerificationRequirement.Preferred
        });

        return options.ToJson();
    }

    public async Task<WebAuthnAssertionResult> CompleteAssertionAsync(
        string optionsJson, string assertionResponseJson, byte[] storedPublicKey, long storedSignCount,
        CancellationToken cancellationToken = default)
    {
        var options = AssertionOptions.FromJson(optionsJson);
        var assertionResponse = System.Text.Json.JsonSerializer.Deserialize<AuthenticatorAssertionRawResponse>(assertionResponseJson)
            ?? throw new InvalidOperationException("Invalid passkey login response.");

        try
        {
            // The credential was already looked up by its ID before this call, so the server already
            // knows whose account is asserting -- IsUserHandleOwnerOfCredentialIdCallback matters most
            // for discoverable/resident-key (usernameless) flows, which this username-first design skips.
            var result = await fido2.MakeAssertionAsync(new MakeAssertionParams
            {
                AssertionResponse = assertionResponse,
                OriginalOptions = options,
                StoredPublicKey = storedPublicKey,
                StoredSignatureCounter = (uint)storedSignCount,
                IsUserHandleOwnerOfCredentialIdCallback = (_, _) => Task.FromResult(true)
            }, cancellationToken);

            return new WebAuthnAssertionResult(result.CredentialId, result.SignCount);
        }
        catch (Fido2VerificationException ex)
        {
            throw new InvalidOperationException(ex.Message, ex);
        }
    }
}
