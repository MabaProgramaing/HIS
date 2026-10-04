namespace GreenLand.Application.Common.Messaging;

/// <summary>
/// Implemented by a billing query whose results should be restricted to the caller's own branch (spec §60
/// Data Scope Permissions -- "User can view invoices BUT only for Hebron Branch"). <c>BillingDataScopeBehavior</c>
/// overrides <see cref="BranchId"/> to the caller's assigned branch whenever a restriction applies -- a client
/// can request a narrower branch they don't actually hold today, but never a different or unrestricted one.
/// The property must be settable (not the record's usual init-only), since the behavior corrects it in place
/// before the request reaches its handler. Mirrors <c>IFacilityScopedReportQuery</c>'s shape exactly.
/// </summary>
public interface IBranchScopedQuery
{
    Guid? BranchId { get; set; }
}

/// <summary>As <see cref="IBranchScopedQuery"/>, restricted to the caller's assigned company instead.</summary>
public interface ICompanyScopedQuery
{
    Guid? CompanyId { get; set; }
}
