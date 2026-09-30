using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.ClientApplications;

internal static class ScopeValidation
{
    /// <summary>Every scope must be a real permission and one an external application is allowed to hold.</summary>
    public static async Task<Error?> CheckAsync(
        IApplicationDbContext dbContext, IReadOnlyCollection<string> scopes, CancellationToken cancellationToken)
    {
        var requested = scopes.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct().ToList();

        if (requested.Count == 0)
            return Error.Validation("ClientApplication.NoScopes", "A client application needs at least one scope.");

        var notGrantable = requested.Where(s => !IntegrationScopes.IsGrantable(s)).ToList();

        if (notGrantable.Count > 0)
        {
            return Error.Validation(
                "ClientApplication.ScopeNotGrantable",
                $"These cannot be granted to an external application: {string.Join(", ", notGrantable)}.");
        }

        var known = await dbContext.Permissions.AsNoTracking()
            .Where(p => requested.Contains(p.Code))
            .Select(p => p.Code)
            .ToListAsync(cancellationToken);

        var unknown = requested.Except(known).ToList();

        return unknown.Count == 0
            ? null
            : Error.Validation("ClientApplication.UnknownScope", $"These are not permission codes: {string.Join(", ", unknown)}.");
    }
}
