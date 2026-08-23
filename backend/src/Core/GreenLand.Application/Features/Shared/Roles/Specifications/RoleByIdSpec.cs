using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.Roles.Specifications;

public sealed class RoleByIdSpec : BaseSpecification<Role>
{
    public RoleByIdSpec(Guid id, bool includePermissions = false, bool tracked = false) : base(r => r.Id == id)
    {
        if (includePermissions)
            AddInclude(r => r.Permissions);

        if (tracked)
            ApplyTracking();
    }
}
