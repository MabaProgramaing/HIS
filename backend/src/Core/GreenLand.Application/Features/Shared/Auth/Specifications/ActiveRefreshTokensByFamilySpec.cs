using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.Auth.Specifications;

public sealed class ActiveRefreshTokensByFamilySpec : BaseSpecification<RefreshToken>
{
    public ActiveRefreshTokensByFamilySpec(Guid familyId)
        : base(t => t.FamilyId == familyId && t.RevokedAt == null)
    {
    }
}
