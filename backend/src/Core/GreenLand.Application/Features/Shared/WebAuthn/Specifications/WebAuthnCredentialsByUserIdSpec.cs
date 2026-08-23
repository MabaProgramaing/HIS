using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.WebAuthn.Specifications;

public sealed class WebAuthnCredentialsByUserIdSpec : BaseSpecification<WebAuthnCredential>
{
    public WebAuthnCredentialsByUserIdSpec(Guid appUserId) : base(c => c.AppUserId == appUserId)
    {
    }
}
