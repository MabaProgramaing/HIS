using GreenLand.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace GreenLand.Identity.Auth;

public sealed class AppLinkBuilder(IOptions<AppLinkSettings> options) : IAppLinkBuilder
{
    public string BuildPasswordResetUrl(string token) =>
        $"{options.Value.PublicUrl.TrimEnd('/')}/reset-password?token={Uri.EscapeDataString(token)}";
}

public sealed class AppLinkSettings
{
    public const string SectionName = "App";

    public required string PublicUrl { get; init; }
}
