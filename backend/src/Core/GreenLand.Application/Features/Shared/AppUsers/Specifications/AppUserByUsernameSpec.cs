using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.AppUsers.Specifications;

public sealed class AppUserByUsernameSpec : BaseSpecification<AppUser>
{
    public AppUserByUsernameSpec(string username, bool includeRolesAndPermissions = false) : base(u => u.Username == username)
    {
        if (includeRolesAndPermissions)
            AddInclude("Roles.Permissions");
    }
}
