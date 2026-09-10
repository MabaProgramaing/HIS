namespace GreenLand.Application.Common.Messaging;

/// <summary>
/// Implemented by a report query whose results should be restricted to the caller's own facility.
/// FacilityScopeBehavior overrides <see cref="FacilityId"/> to the caller's resolved facility whenever a
/// restriction applies (see <c>ICurrentUserFacilityScopeResolver</c>) -- a client can request a narrower
/// facility they don't actually hold today (there is only ever one), but never a different or unrestricted
/// one. The property must be settable (not the record's usual init-only), since the behavior corrects it
/// in place before the request reaches its handler.
/// </summary>
public interface IFacilityScopedReportQuery
{
    Guid? FacilityId { get; set; }

    /// <summary>
    /// The permission that lets a caller read across facilities.
    ///
    /// Defaulted to HR's, which is where this mechanism started and what its nine existing
    /// implementers rely on. A module with its own idea of who may look across sites overrides it --
    /// inventory does, because a storekeeper's reach should not be decided by an HR report
    /// permission.
    /// </summary>
    string CrossFacilityPermissionCode => "hr:reports:cross-facility:read";
}
