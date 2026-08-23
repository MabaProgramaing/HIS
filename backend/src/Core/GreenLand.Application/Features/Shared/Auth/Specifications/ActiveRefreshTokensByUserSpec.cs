using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.Auth.Specifications;

public sealed class ActiveRefreshTokensByUserSpec : BaseSpecification<RefreshToken>
{
    public ActiveRefreshTokensByUserSpec(Guid appUserId)
        : base(t => t.AppUserId == appUserId && t.RevokedAt == null)
    {
        ApplyTracking();
    }
}
