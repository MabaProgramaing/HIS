using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.AppUsers.Specifications;

public sealed class AppUserByUsernameSpec : BaseSpecification<AppUser>
{
    public AppUserByUsernameSpec(string username) : base(u => u.Username == username)
    {
    }
}
