using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.Roles.Specifications;

public sealed class PermissionsByCodesSpec : BaseSpecification<Permission>
{
    public PermissionsByCodesSpec(IReadOnlyCollection<string> codes, bool tracked = false)
        : base(p => codes.Contains(p.Code))
    {
        if (tracked)
            ApplyTracking();
    }
}
