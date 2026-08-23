using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Shared.AppUsers.Specifications;

public sealed class AppUserByEmailSpec : BaseSpecification<AppUser>
{
    public AppUserByEmailSpec(string email, bool tracked = false) : base(u => u.ContactInfo.Email == email)
    {
        if (tracked)
            ApplyTracking();
    }
}
