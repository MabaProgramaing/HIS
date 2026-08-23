using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.Auth.Specifications;

public sealed class RefreshTokenByHashSpec : BaseSpecification<RefreshToken>
{
    public RefreshTokenByHashSpec(string tokenHash) : base(t => t.TokenHash == tokenHash)
    {
    }
}
