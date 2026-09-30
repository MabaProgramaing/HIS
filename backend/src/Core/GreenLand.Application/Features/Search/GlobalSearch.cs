using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;

namespace GreenLand.Application.Features.Search;

// ---- Contracts -------------------------------------------------------------------------------

/// <summary>One thing found: what it is, how to say it, and where it lives.</summary>
/// <param name="Type">The entity kind the hit belongs to (<c>item</c>, <c>lot</c>, <c>purchase-order</c>, …); the palette groups by it.</param>
/// <param name="Route">Absolute app route (<c>/inventory/items/{id}</c>): a client inside that app turns it into a router link, any other opens it as a plain navigation.</param>
/// <param name="Score">Higher is a better match; the handler orders within a type by it, then by title.</param>
public sealed record SearchHitDto(
    string Type,
    Guid Id,
    string Title,
    string? Subtitle,
    string Route,
    int Score);

public sealed record SearchGroupDto(string Type, IReadOnlyList<SearchHitDto> Hits);

public sealed record SearchResultDto(string Query, string? Module, IReadOnlyList<SearchGroupDto> Groups);

/// <summary>
/// What a module contributes to global search (HIS-063). One provider per entity kind, registered in
/// DI; the handler runs every provider of the requested module the caller may read, so a permission
/// filters results before they are ever queried, not after.
/// </summary>
public interface ISearchProvider
{
    /// <summary>The module the provider belongs to (<c>inventory</c>, <c>pharmacy</c>).</summary>
    string Module { get; }

    /// <summary>The entity kind of every hit the provider returns.</summary>
    string Type { get; }

    /// <summary>The read permission the caller needs for this kind; without it the provider is skipped.</summary>
    string PermissionCode { get; }

    /// <param name="term">Trimmed, lower-cased, at least two characters.</param>
    /// <param name="facilityId">The caller's facility when restricted; null means unrestricted.</param>
    Task<IReadOnlyList<SearchHitDto>> SearchAsync(string term, Guid? facilityId, int limit, CancellationToken cancellationToken);
}

/// <summary>Score helpers shared by providers so "exact code first, then prefix, then contains" means the same everywhere.</summary>
public static class SearchScoring
{
    public const int Exact = 100;
    public const int Prefix = 60;
    public const int Contains = 30;

    public static int Score(string term, params string?[] fields)
    {
        var best = 0;
        foreach (var field in fields)
        {
            if (string.IsNullOrEmpty(field))
                continue;

            var value = field.ToLowerInvariant();
            var score = value == term ? Exact : value.StartsWith(term) ? Prefix : value.Contains(term) ? Contains : 0;
            best = Math.Max(best, score);
        }

        return best;
    }

    /// <summary>The LIKE pattern for a term, with the wildcards a user might type escaped.</summary>
    public static string Pattern(string term) =>
        "%" + term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
}

// ---- Query -----------------------------------------------------------------------------------

/// <summary>
/// The palette's search (HIS-063): one request, every provider of the module the caller may read,
/// top <see cref="PerType"/> per kind. Facility-scoped through the module's own cross-facility
/// permission so a restricted storekeeper's palette is as narrow as their lists.
/// </summary>
public sealed record GlobalSearchQuery(string Q, string? Module = null, int PerType = 8)
    : IQuery<Result<SearchResultDto>>, IRequirePermission, IFacilityScopedReportQuery
{
    public string PermissionCode => Module is null ? "module:inventory" : $"module:{Module.ToLowerInvariant()}";

    public Guid? FacilityId { get; set; }

    string IFacilityScopedReportQuery.CrossFacilityPermissionCode => Module?.ToLowerInvariant() == "pharmacy"
        ? "pharmacy:orders:cross-facility:read"
        : "inventory:reports:cross-facility:read";
}

public sealed class GlobalSearchQueryValidator : AbstractValidator<GlobalSearchQuery>
{
    public GlobalSearchQueryValidator()
    {
        RuleFor(x => x.Q).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Module).MaximumLength(32);
        RuleFor(x => x.PerType).InclusiveBetween(1, 25);
    }
}

public sealed class GlobalSearchQueryHandler(IEnumerable<ISearchProvider> providers, ICurrentUserService currentUser)
    : IRequestHandler<GlobalSearchQuery, Result<SearchResultDto>>
{
    public async Task<Result<SearchResultDto>> Handle(GlobalSearchQuery request, CancellationToken cancellationToken)
    {
        var term = request.Q.Trim().ToLowerInvariant();
        var module = request.Module?.Trim().ToLowerInvariant();

        var groups = new List<SearchGroupDto>();

        foreach (var provider in providers)
        {
            if (module is not null && !string.Equals(provider.Module, module, StringComparison.OrdinalIgnoreCase))
                continue;

            // The permission gate is the point: a kind the caller cannot list is not searched, so the
            // palette can never leak a supplier's name to someone who may not open suppliers.
            if (!currentUser.HasPermission(provider.PermissionCode))
                continue;

            var hits = await provider.SearchAsync(term, request.FacilityId, request.PerType, cancellationToken);
            if (hits.Count == 0)
                continue;

            groups.Add(new SearchGroupDto(
                provider.Type,
                hits.OrderByDescending(h => h.Score).ThenBy(h => h.Title, StringComparer.OrdinalIgnoreCase).Take(request.PerType).ToList()));
        }

        // Kinds with an exact match float to the top of the palette.
        var ordered = groups
            .OrderByDescending(g => g.Hits.Max(h => h.Score))
            .ToList();

        return Result.Success(new SearchResultDto(request.Q.Trim(), module, ordered));
    }
}
