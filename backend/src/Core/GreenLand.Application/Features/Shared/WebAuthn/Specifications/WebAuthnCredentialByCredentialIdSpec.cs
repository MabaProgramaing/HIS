using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.WebAuthn.Specifications;

public sealed class WebAuthnCredentialByCredentialIdSpec : BaseSpecification<WebAuthnCredential>
{
    public WebAuthnCredentialByCredentialIdSpec(byte[] credentialId, bool tracked = false)
        : base(c => c.CredentialId == credentialId)
    {
        if (tracked)
            ApplyTracking();
    }
}
