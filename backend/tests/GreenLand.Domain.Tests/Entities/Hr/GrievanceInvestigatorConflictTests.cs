using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Domain.Tests.Entities.Hr;

/// <summary>
/// An interested party cannot investigate a grievance (HIS-234).
///
/// <para>
/// <b>What was wrong.</b> <c>AssignInvestigator</c> guarded the status and that the id was non-empty, and
/// nothing anywhere compared the investigator to <c>AgainstEmployeeId</c>. So a grievance filed against
/// somebody could be assigned to that same person to investigate — and since <c>Resolve</c> and
/// <c>Dismiss</c> sit behind the same blanket <c>hr:grievances:write</c>, they could close it too.
/// </para>
///
/// <para>
/// <b>This is a port, not a proposal.</b> The rule is stated three times in this codebase, each time thrown
/// from the entity: <c>PharmacyBreakGlassAccess.Review</c> (<i>"Break-glass access is not reviewed by the
/// person who opened it"</i>), <c>OnCallAssignment</c> (<i>"An employee cannot be their own backup"</i>) and
/// <c>WorkflowDelegation</c> (<i>"A user cannot delegate to themselves"</i>). The break-glass one is the shape
/// copied here: an <c>ArgumentException</c> naming the parameter, from the layer that cannot be bypassed.
/// </para>
///
/// <para>
/// <b>The exposure is narrow and these tests do not pretend otherwise.</b> Only two seeded roles hold
/// <c>hr:grievances:write</c>, and the prefix sits in <c>RestrictedFromAdministratorPermissionPrefixes</c> so
/// even Administrator is excluded. The case this closes is a grievance filed against an Employee Relations
/// User, investigated and closed by that same user — which is exactly the complaint a grievance process has to
/// be able to handle, since complaints about how Employee Relations behaved land in Employee Relations.
/// </para>
/// </summary>
public class GrievanceInvestigatorConflictTests
{
    private static readonly DateOnly Filed = new(2026, 6, 1);

    [Fact]
    public void ThePersonItIsFiledAgainst_CannotInvestigate()
    {
        var accused = Guid.CreateVersion7();
        var grievance = Grievance.Create(
            Guid.CreateVersion7(), isAnonymous: false, accused, GrievanceCategory.Harassment,
            "Described in the complaint.", Filed, ConfidentialityLevel.Restricted);

        var refused = Assert.Throws<ArgumentException>(() => grievance.AssignInvestigator(accused, null));

        Assert.Contains("not investigated by the person it is filed against", refused.Message, StringComparison.Ordinal);

        // Refused means refused: the grievance is still Filed and has no investigator, so a caller that
        // swallowed the exception could not leave it half-assigned.
        Assert.Equal(GrievanceStatus.Filed, grievance.Status);
        Assert.Null(grievance.InvestigatorId);
    }

    [Fact]
    public void ThePersonWhoFiledIt_CannotInvestigate()
    {
        // The second case, decided rather than inherited: the complainant is as interested a party as the
        // accused, and all three precedents are "the actor may not be the subject of their own review".
        var complainant = Guid.CreateVersion7();
        var grievance = Grievance.Create(
            complainant, isAnonymous: false, Guid.CreateVersion7(), GrievanceCategory.Harassment,
            "Described in the complaint.", Filed, ConfidentialityLevel.Restricted);

        var refused = Assert.Throws<ArgumentException>(() => grievance.AssignInvestigator(complainant, null));

        Assert.Contains("not investigated by the person who filed it", refused.Message, StringComparison.Ordinal);
        Assert.Equal(GrievanceStatus.Filed, grievance.Status);
    }

    [Fact]
    public void AnUninvolvedEmployee_CanStillInvestigate()
    {
        // The control. A guard that refused everybody would pass both tests above and be useless.
        var grievance = Grievance.Create(
            Guid.CreateVersion7(), isAnonymous: false, Guid.CreateVersion7(), GrievanceCategory.Harassment,
            "Described in the complaint.", Filed, ConfidentialityLevel.Restricted);

        var investigator = Guid.CreateVersion7();
        grievance.AssignInvestigator(investigator, new DateOnly(2026, 6, 15));

        Assert.Equal(investigator, grievance.InvestigatorId);
        Assert.Equal(GrievanceStatus.UnderReview, grievance.Status);
        Assert.Equal(new DateOnly(2026, 6, 15), grievance.SlaDueDate);
    }

    [Fact]
    public void AGrievanceAgainstNoNamedPerson_CanBeAssignedToAnyone()
    {
        // AgainstEmployeeId is nullable -- a grievance about a process rather than a person. Comparing a Guid
        // to a null Guid? is false, so this must not be blocked; if it were, the guard would have broken a
        // whole category of grievance to fix one case.
        var grievance = Grievance.Create(
            Guid.CreateVersion7(), isAnonymous: false, againstEmployeeId: null, GrievanceCategory.WorkingConditions,
            "The ward rota leaves no handover time.", Filed, ConfidentialityLevel.Internal);

        var investigator = Guid.CreateVersion7();
        grievance.AssignInvestigator(investigator, null);

        Assert.Equal(investigator, grievance.InvestigatorId);
    }

    [Fact]
    public void AnAnonymousGrievance_CanBeAssignedToAnyone()
    {
        // EmployeeId is null by construction on an anonymous grievance -- Create throws if it is not -- so
        // the complainant comparison has nothing to match and must not refuse.
        var grievance = Grievance.Create(
            employeeId: null, isAnonymous: true, Guid.CreateVersion7(), GrievanceCategory.Harassment,
            "Reported anonymously.", Filed, ConfidentialityLevel.Restricted);

        var investigator = Guid.CreateVersion7();
        grievance.AssignInvestigator(investigator, null);

        Assert.Equal(investigator, grievance.InvestigatorId);
    }

    [Fact]
    public void TheEmptyGuidIsStillRefused_ForItsOwnReason()
    {
        // The pre-existing guard has to keep its own message: Guid.Empty is neither the accused nor the
        // complainant, and reporting it as a conflict of interest would send somebody looking for the wrong
        // problem.
        var grievance = Grievance.Create(
            Guid.CreateVersion7(), isAnonymous: false, Guid.CreateVersion7(), GrievanceCategory.Harassment,
            "Described in the complaint.", Filed, ConfidentialityLevel.Restricted);

        var refused = Assert.Throws<ArgumentException>(() => grievance.AssignInvestigator(Guid.Empty, null));

        Assert.Contains("Investigator is required", refused.Message, StringComparison.Ordinal);
    }
}
