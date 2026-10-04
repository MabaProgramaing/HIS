using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// Restricts one user's own billing document lists to a single branch and/or company (spec §60 Data Scope
/// Permissions -- "User can view invoices BUT only for Hebron Branch"). At most one row per user. A null
/// <see cref="BranchId"/>/<see cref="CompanyId"/> means that dimension is unrestricted for them; a caller
/// holding the matching cross-branch/cross-company permission is never restricted regardless of this row
/// (see <c>IBillingDataScopeResolver</c>). Deliberately a single value per dimension, not a set -- the same
/// shape spec's own example describes, and the one this codebase's Inventory/HR facility-scope precedent
/// already uses; a user needing more than one branch is the (rare) case for the cross-branch permission.
/// </summary>
public sealed class BillingDataScope : AuditableEntity
{
    public Guid UserId { get; private set; }

    public Guid? BranchId { get; private set; }

    public Guid? CompanyId { get; private set; }

    private BillingDataScope()
    {
    }

    public static BillingDataScope Create(Guid userId, Guid? branchId, Guid? companyId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User is required.", nameof(userId));

        return new BillingDataScope { UserId = userId, BranchId = branchId, CompanyId = companyId };
    }

    public void Set(Guid? branchId, Guid? companyId)
    {
        BranchId = branchId;
        CompanyId = companyId;
    }
}
