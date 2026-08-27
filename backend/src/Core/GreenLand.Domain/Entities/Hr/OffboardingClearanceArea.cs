namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// The real clearance areas spec §98 lists, one <see cref="OffboardingClearance"/> row per area per case.
/// The spec lists "IT clearance" and "Access revocation" as two separate steps; this build has exactly one
/// real system to check either against (the Identity <see cref="AppUser"/> account, via
/// <c>RevokeEmployeeUserAccountCommand</c> -- spec §96, Phase 13) -- there is no separate device/network/VPN
/// access system anywhere in this codebase, so the two spec steps collapse into the single
/// <see cref="AccessRevocation"/> value rather than faking a second, redundant check.
/// <see cref="PharmacyClearance"/>/<see cref="LaboratoryClearance"/>/<see cref="LibraryClearance"/> are
/// spec §98's "if relevant" conditional steps -- only created for a case whose employee's <c>Position</c>'s
/// <c>OrgUnit</c>/<c>Job</c> name/category text-matches the area, the one real signal this build has for
/// "relevant" (see <c>StartOffboardingClearanceCommandHandler</c>).
/// </summary>
public enum OffboardingClearanceArea
{
    AssetReturn = 1,
    AccessRevocation = 2,
    FinanceClearance = 3,
    DepartmentClearance = 4,
    LoanSettlement = 5,
    LeaveSettlement = 6,
    PharmacyClearance = 7,
    LaboratoryClearance = 8,
    LibraryClearance = 9
}
