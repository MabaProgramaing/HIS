using GreenLand.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GreenLand.Infrastructure.Services;

/// <summary>
/// Reads the shell's facility context off the current request: <c>?facilityId=&lt;guid&gt;</c>.
/// Anything that is not a GUID reads as "none asked for" rather than an error, since a malformed
/// value can only come from a hand-edited URL and the worst it should do is show the default view.
/// </summary>
public sealed class RequestedFacilityAccessor(IHttpContextAccessor httpContextAccessor) : IRequestedFacilityAccessor
{
    public Guid? RequestedFacilityId
    {
        get
        {
            var raw = httpContextAccessor.HttpContext?.Request.Query["facilityId"].ToString();
            return Guid.TryParse(raw, out var id) && id != Guid.Empty ? id : null;
        }
    }
}
