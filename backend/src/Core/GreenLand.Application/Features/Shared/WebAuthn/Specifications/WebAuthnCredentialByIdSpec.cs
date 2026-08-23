using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.WebAuthn.Specifications;

public sealed class WebAuthnCredentialByIdSpec : BaseSpecification<WebAuthnCredential>
{
    public WebAuthnCredentialByIdSpec(Guid id, bool tracked = false) : base(c => c.Id == id)
    {
        if (tracked)
            ApplyTracking();
    }
}
