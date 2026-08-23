using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.Roles.Specifications;

public sealed class RoleByNameSpec : BaseSpecification<Role>
{
    public RoleByNameSpec(string name, bool includePermissions = false, bool tracked = false)
        : base(r => r.Name == name)
    {
        if (includePermissions)
            AddInclude(r => r.Permissions);

        if (tracked)
            ApplyTracking();
    }
}
