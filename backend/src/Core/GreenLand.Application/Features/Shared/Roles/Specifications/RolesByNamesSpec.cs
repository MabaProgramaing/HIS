using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.Roles.Specifications;

public sealed class RolesByNamesSpec : BaseSpecification<Role>
{
    public RolesByNamesSpec(IReadOnlyCollection<string> names, bool tracked = false)
        : base(r => names.Contains(r.Name))
    {
        if (tracked)
            ApplyTracking();
    }
}
