using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Branches;

/// <summary>A document naming a branch must name an active one.</summary>
internal static class BranchChecks
{
    public static async Task<Error?> InvalidAsync(IApplicationDbContext dbContext, Guid? branchId, string errorPrefix, CancellationToken cancellationToken) =>
        branchId is { } id && !await dbContext.Branches.AsNoTracking().AnyAsync(b => b.Id == id && b.IsActive, cancellationToken)
            ? Error.Validation($"{errorPrefix}.InvalidBranch", "The specified branch does not exist or is deactivated.")
            : null;
}
