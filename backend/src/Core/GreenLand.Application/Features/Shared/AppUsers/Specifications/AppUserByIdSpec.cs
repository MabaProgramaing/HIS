using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.AppUsers.Specifications;

public sealed class AppUserByIdSpec : BaseSpecification<AppUser>
{
    public AppUserByIdSpec(Guid id, bool includeRoles = false, bool tracked = false) : base(u => u.Id == id)
    {
        if (includeRoles)
            AddInclude("Roles.Permissions");

        if (tracked)
            ApplyTracking();
    }
}
