namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Spec §60 Data Scope Permissions: resolves whether the current caller's billing document lists should be
/// restricted to a single branch and/or company, from their own <c>BillingDataScope</c> assignment.
/// </summary>
public interface IBillingDataScopeResolver
{
    /// <summary>
    /// The branch to restrict the caller to, or <c>null</c> if no restriction applies -- either because they
    /// hold <c>billing:data-scope:cross-branch:read</c>, or their assignment (if any) names no branch.
    /// </summary>
    Task<Guid?> ResolveRestrictedBranchIdAsync(CancellationToken cancellationToken);

    /// <summary>As above, for company instead of branch (<c>billing:data-scope:cross-company:read</c>).</summary>
    Task<Guid?> ResolveRestrictedCompanyIdAsync(CancellationToken cancellationToken);
}
