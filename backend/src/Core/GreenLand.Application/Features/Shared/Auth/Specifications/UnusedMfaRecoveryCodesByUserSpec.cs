using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.Auth.Specifications;

public sealed class UnusedMfaRecoveryCodesByUserSpec : BaseSpecification<MfaRecoveryCode>
{
    public UnusedMfaRecoveryCodesByUserSpec(Guid appUserId)
        : base(c => c.AppUserId == appUserId && c.UsedAt == null)
    {
        ApplyTracking();
    }
}
