using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Integration;

/// <summary>
/// An external system allowed to call this API on its own behalf -- a POS, an e-commerce store, a bank
/// feed (spec §97, §99 Client Applications). It holds no credentials itself; those are its
/// <see cref="ApiKey"/>s, so a credential can be rotated or revoked without touching the application.
/// <see cref="Scopes"/> are permission codes: the application can do exactly what those permissions
/// allow and nothing else (spec §99 scope-based permissions).
/// </summary>
public sealed class ClientApplication : AuditableEntity
{
    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>Comma-separated permission codes. Codes contain no commas, and it keeps the column portable.</summary>
    public string ScopeList { get; private set; } = string.Empty;

    public IReadOnlyList<string> Scopes => ScopeList.Split(',', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Comma-separated canonical address ranges the application may call from; empty means from anywhere.</summary>
    public string AllowedIpRangeList { get; private set; } = string.Empty;

    public IReadOnlyList<string> AllowedIpRanges => AllowedIpRangeList.Split(',', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Most requests a minute the application's keys may make in total; null means the server default.</summary>
    public int? RateLimitPerMinute { get; private set; }

    /// <summary>The highest limit that can be set, so a typo cannot mean "no limit" by another name.</summary>
    public const int MaxRateLimitPerMinute = 100_000;

    /// <summary>Whether a request from <paramref name="address"/> is allowed: always, when no ranges are set.</summary>
    public bool AllowsAddress(string? address) => AllowedIpRanges.Count == 0 || IpAllowList.Contains(AllowedIpRanges, address);

    /// <summary>Replaces the allow-list (an empty list means from anywhere) and the rate limit (null means the server default).</summary>
    public void SetAccessLimits(IEnumerable<string> ipRanges, int? rateLimitPerMinute)
    {
        var normalized = new List<string>();

        foreach (var entry in ipRanges.Where(e => !string.IsNullOrWhiteSpace(e)))
        {
            var range = IpAllowList.Normalize(entry)
                ?? throw new ArgumentException($"'{entry.Trim()}' is not an IP address or CIDR range.", nameof(ipRanges));

            if (!normalized.Contains(range))
                normalized.Add(range);
        }

        if (normalized.Count > 50)
            throw new ArgumentException("At most 50 address ranges can be listed.", nameof(ipRanges));

        if (rateLimitPerMinute is < 1 or > MaxRateLimitPerMinute)
            throw new ArgumentOutOfRangeException(nameof(rateLimitPerMinute), $"The rate limit must be between 1 and {MaxRateLimitPerMinute} a minute.");

        AllowedIpRangeList = string.Join(',', normalized.OrderBy(r => r, StringComparer.Ordinal));
        RateLimitPerMinute = rateLimitPerMinute;
    }

    private ClientApplication()
    {
    }

    public static ClientApplication Create(string name, string? description, IEnumerable<string> scopes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Client application name is required.", nameof(name));

        var application = new ClientApplication
        {
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
        };

        application.SetScopes(scopes);

        return application;
    }

    public void Update(string? description, IEnumerable<string> scopes)
    {
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SetScopes(scopes);
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    private void SetScopes(IEnumerable<string> scopes)
    {
        var distinct = scopes
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();

        if (distinct.Count == 0)
            throw new ArgumentException("A client application needs at least one scope; with none it could do nothing.", nameof(scopes));

        if (distinct.Any(s => s.Contains(',')))
            throw new ArgumentException("A scope is a permission code and cannot contain a comma.", nameof(scopes));

        ScopeList = string.Join(',', distinct);
    }
}
