using System.Text.Json;

namespace GreenLand.Application.Features.Shared.WebAuthn;

/// <summary>
/// The one reader of a browser-supplied WebAuthn ceremony response (HIS-184), shared by the validator that
/// must refuse what cannot be used and the handler that has to work with whatever got through.
///
/// <para>
/// <b>What was wrong.</b> Both complete-ceremony commands validated their JSON payload with
/// <c>.NotEmpty()</c> and nothing else, then deserialized it — twice on the login path and once on
/// registration. <c>ExceptionHandlingBehavior</c> logs and rethrows, so a malformed body became a
/// <c>LogError</c> and a <b>500</b> where the honest answer is a <b>400 naming the field</b>. Same shape as
/// HIS-163's <c>ConditionJson</c>, one endpoint over.
/// </para>
///
/// <para>
/// <b>Why validating with the reader, rather than wrapping the deserialize in a try/catch.</b> A catch fixes
/// the status code and leaves the arrangement that produced the bug: the next parser gets added behind
/// another <c>.NotEmpty()</c>, and the writer goes on accepting payloads the reader cannot use. Asking the
/// reader itself is the only arrangement in which the two cannot disagree.
/// </para>
///
/// <para>
/// <b>The one thing this reader cannot be, and it is deliberate.</b> <c>WebAuthnService</c> deserializes into
/// <c>Fido2NetLib</c>'s own response types, and the Application layer <b>does not reference Fido2NetLib</b> —
/// <see cref="GreenLand.Application.Common.Interfaces.IWebAuthnService"/>'s doc comment makes that a rule,
/// and <c>CompletePasskeyLoginCommandHandler</c> repeats it. So this cannot literally call the library's
/// parser. What it does instead is pin the <b>shape that parser requires</b>: every field it reads must be
/// present and must be a JSON string. <c>System.Text.Json</c> throws only for malformed JSON or a value it
/// cannot convert to the target type, so a payload that satisfies this cannot make the library's
/// deserialize throw — which is the property the fix needs, reached the only way the layering allows.
/// </para>
/// </summary>
public static class WebAuthnResponseReader
{
    /// <summary>
    /// Reads a login assertion, returning the credential id the handler needs — the same parse the handler
    /// used to do privately, now asked at the boundary as well.
    /// </summary>
    public static bool TryReadAssertion(string? assertionResponseJson, out byte[] credentialId, out string? error)
    {
        credentialId = [];

        if (!TryReadCeremonyResponse(
                assertionResponseJson,
                "assertion",
                ["clientDataJSON", "authenticatorData", "signature"],
                out var root,
                out error))
        {
            return false;
        }

        var id = root.GetProperty("id").GetString()!;

        if (!TryDecodeBase64Url(id, out credentialId))
        {
            error = "The credential id in the assertion is not valid base64url.";
            return false;
        }

        return true;
    }

    /// <summary>Reads a registration attestation. The handler needs nothing out of it; the service does.</summary>
    public static bool TryReadAttestation(string? attestationResponseJson, out string? error) =>
        TryReadCeremonyResponse(
            attestationResponseJson,
            "attestation",
            ["clientDataJSON", "attestationObject"],
            out _,
            out error);

    /// <summary>
    /// The part both ceremonies share: a JSON object carrying a credential id and a <c>response</c> object
    /// whose named members are strings.
    /// </summary>
    private static bool TryReadCeremonyResponse(
        string? json,
        string ceremony,
        string[] requiredResponseMembers,
        out JsonElement root,
        out string? error)
    {
        root = default;
        error = null;

        if (string.IsNullOrWhiteSpace(json))
        {
            error = $"The {ceremony} response is empty.";
            return false;
        }

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            error = $"The {ceremony} response is not well-formed JSON: {exception.Message}";
            return false;
        }

        // The element is only valid while the document lives, and every caller either reads it immediately
        // or ignores it, so the document is disposed here rather than handed out.
        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = $"The {ceremony} response must be a JSON object.";
                return false;
            }

            root = document.RootElement.Clone();
        }

        if (!TryReadRequiredString(root, "id", ceremony, out error))
            return false;

        if (!root.TryGetProperty("response", out var response) || response.ValueKind != JsonValueKind.Object)
        {
            error = $"The {ceremony} response is missing its 'response' object.";
            return false;
        }

        foreach (var member in requiredResponseMembers)
        {
            if (!TryReadRequiredString(response, member, ceremony, out error))
                return false;
        }

        // Optional members are checked for TYPE but not for presence: a browser omits userHandle for a
        // non-resident credential, and rejecting that would refuse a legitimate ceremony. What must not
        // happen is a number or an object where the library expects a string, because that is the other
        // thing System.Text.Json throws on.
        foreach (var optional in new[] { "rawId", "type" })
        {
            if (root.TryGetProperty(optional, out var value)
                && value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            {
                error = $"The {ceremony} response has a non-string '{optional}'.";
                return false;
            }
        }

        if (response.TryGetProperty("userHandle", out var userHandle)
            && userHandle.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
        {
            error = $"The {ceremony} response has a non-string 'userHandle'.";
            return false;
        }

        return true;
    }

    private static bool TryReadRequiredString(JsonElement owner, string name, string ceremony, out string? error)
    {
        error = null;

        if (!owner.TryGetProperty(name, out var value))
        {
            error = $"The {ceremony} response is missing '{name}'.";
            return false;
        }

        if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        {
            error = $"The {ceremony} response has an empty or non-string '{name}'.";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Base64url, the encoding the WebAuthn spec uses for a credential id. Lifted verbatim from the private
    /// method in <c>CompletePasskeyLoginCommandHandler</c> so the handler and the validator decode the same
    /// way; a validator that accepted an id the handler could not decode would be a check that moved the
    /// failure rather than removing it.
    /// </summary>
    private static bool TryDecodeBase64Url(string base64Url, out byte[] bytes)
    {
        var base64 = base64Url.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');

        try
        {
            bytes = Convert.FromBase64String(base64);
            return bytes.Length > 0;
        }
        catch (FormatException)
        {
            bytes = [];
            return false;
        }
    }
}
