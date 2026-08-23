using GreenLand.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace GreenLand.Infrastructure.Services;

public sealed class SessionSecurityPolicy(IOptions<SessionSecuritySettings> options) : ISessionSecurityPolicy
{
    public TimeSpan IdleTimeout => TimeSpan.FromMinutes(options.Value.IdleTimeoutMinutes);

    public TimeSpan AbsoluteTimeout => TimeSpan.FromDays(options.Value.AbsoluteTimeoutDays);
}
