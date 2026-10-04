using GreenLand.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Services;

public sealed class BillingDataScopeResolver(IApplicationDbContext dbContext, ICurrentUserService currentUser) : IBillingDataScopeResolver
{
    public const string CrossBranchPermissionCode = "billing:data-scope:cross-branch:read";
    public const string CrossCompanyPermissionCode = "billing:data-scope:cross-company:read";

    public async Task<Guid?> ResolveRestrictedBranchIdAsync(CancellationToken cancellationToken)
    {
        if (currentUser.HasPermission(CrossBranchPermissionCode))
            return null;

        return await FindScopeAsync(cancellationToken) is { BranchId: { } branchId } ? branchId : null;
    }

    public async Task<Guid?> ResolveRestrictedCompanyIdAsync(CancellationToken cancellationToken)
    {
        if (currentUser.HasPermission(CrossCompanyPermissionCode))
            return null;

        return await FindScopeAsync(cancellationToken) is { CompanyId: { } companyId } ? companyId : null;
    }

    private Task<Domain.Entities.Billing.BillingDataScope?> FindScopeAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Task.FromResult<Domain.Entities.Billing.BillingDataScope?>(null);

        return dbContext.BillingDataScopes.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
    }
}
