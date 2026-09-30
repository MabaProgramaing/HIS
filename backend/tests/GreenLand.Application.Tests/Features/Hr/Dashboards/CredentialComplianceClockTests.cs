using GreenLand.Application.Features.Hr.Dashboards;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Dashboards;

/// <summary>
/// The credential-compliance percentage is decided against the clock, not against a stored verdict (HIS-241).
///
/// <para>
/// <b>The status is a human opinion, not a fact about the date.</b>
/// <c>CredentialVerificationStatus.Expired</c> is reachable from exactly one place —
/// <c>MarkCredentialExpiredCommand</c>, called from <c>CredentialsController</c> — and no job, schedule or
/// domain event sets it; <c>CredentialExpiryNotificationJob</c> only notifies. So a licence that lapsed last
/// month is still <c>Verified</c> until somebody presses a button, and
/// <c>DashboardMetrics.ComputeCredentialComplianceAsync</c> counted <c>Verified</c> with <b>no date comparison
/// anywhere in the method</b> — it did not even take an <see cref="Application.Common.Interfaces.IDateTimeProvider"/>.
/// The figure was optimistic by exactly the number of credentials that had lapsed since the last time anybody
/// pressed it, drifting further the longer nobody did.
/// </para>
///
/// <para>
/// <b>Nothing unsafe was permitted, and that is why this is a measurement fix.</b> Every gating path already
/// re-decided against the clock: <c>GetEmployeeCredentialComplianceQueryHandler</c>,
/// <c>ListEligibleForDepartmentQueryHandler</c>, <c>RosterConflictDetector</c>'s blocking branch, and
/// <c>PharmacyCredentialRules.LicencePermits</c>. All four are untouched by HIS-241.
/// </para>
/// </summary>
public sealed class CredentialComplianceClockTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _dateTimeProvider = new();
    private readonly DateOnly _today = DateOnly.FromDateTime(DateTime.UtcNow.Date);

    private Guid _employeeId;

    public CredentialComplianceClockTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        var employee = Employee.Create(
            "EMP1", PersonName.Create("Sara", "Youssef"), Gender.Female, new DateOnly(1990, 1, 1),
            _today.AddYears(-2), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
    }

    public void Dispose() => _fixture.Dispose();

    /// <summary>A verified credential with the given expiry, saved. Null means "never expires".</summary>
    private Credential AddVerifiedCredential(string number, DateOnly? expiry)
    {
        var credential = Credential.Create(
            _employeeId, CredentialCategory.ProfessionalLicense, number, "Ministry of Health", "AE",
            _today.AddYears(-1), expiry, null, null);

        credential.SubmitForVerification();
        credential.MarkVerified("QA Officer", DateTimeOffset.UtcNow, "Primary source", "MOH registry", true);

        _fixture.DbContext.Credentials.Add(credential);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return credential;
    }

    private Task<CredentialComplianceResultDto> Compliance() =>
        DashboardMetrics.ComputeCredentialComplianceAsync(
            _fixture.DbContext, _dateTimeProvider, null, CancellationToken.None);

    [Fact]
    public async Task ALicenceThatLapsedLastMonth_IsNotCompliant_ThoughItStillSaysVerified()
    {
        // Acceptance (a). Two credentials, one valid and one lapsed a month ago, and NEITHER has been marked
        // expired -- because marking it is a button somebody presses and nobody has.
        AddVerifiedCredential("LIC-VALID", _today.AddDays(30));
        AddVerifiedCredential("LIC-LAPSED", _today.AddDays(-30));

        var result = await Compliance();

        Assert.Equal(2, result.TotalCredentials);

        // Before HIS-241 this was 2 and 100 % -- the stored verdict said Verified for both.
        Assert.Equal(1, result.CompliantCredentials);
        Assert.Equal(50m, result.CompliancePercent);
    }

    [Fact]
    public async Task ACredentialThatExpiresToday_IsStillCompliantToday()
    {
        // The boundary, and it is the gating handler's boundary rather than a choice made here:
        // GetEmployeeCredentialComplianceQueryHandler accepts ExpiryDate >= today, so the last day counts.
        AddVerifiedCredential("LIC-TODAY", _today);

        var result = await Compliance();

        Assert.Equal(100m, result.CompliancePercent);
    }

    [Fact]
    public async Task ACredentialWithNoExpiryDate_IsStillCompliant()
    {
        // The control that keeps the date test from becoming a stricter rule than the gate's: a credential
        // that never expires has nothing to compare, and the gate says (ExpiryDate is null || >= today).
        AddVerifiedCredential("LIC-FOREVER", null);

        var result = await Compliance();

        Assert.Equal(1, result.CompliantCredentials);
        Assert.Equal(100m, result.CompliancePercent);
    }

    [Fact]
    public async Task AnExpiringStatusCountsAsCompliant_BecauseTheGatingPathsSayItIs()
    {
        // The scope-1 decision, pinned. "Compliant" here now means what all four gating paths mean by it:
        // (Verified or Expiring) and not lapsed. A narrower definition on the dashboard would contradict them
        // in the other direction -- a nurse the roster lets work while the dashboard counts her uncertified.
        //
        // Set through EF's own tracker because there is NO writer for this status anywhere in the codebase --
        // no MarkExpiring on Credential, no job, nothing. That absence is the honest caveat on this arm: it is
        // here for agreement with the gate, and it is inert until something can set the status.
        var credential = AddVerifiedCredential("LIC-EXPIRING", _today.AddDays(10));

        var tracked = _fixture.DbContext.Credentials.Single(c => c.Id == credential.Id);
        _fixture.DbContext.Entry(tracked).Property(c => c.Status).CurrentValue = CredentialVerificationStatus.Expiring;
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Compliance();

        Assert.Equal(1, result.CompliantCredentials);
        Assert.Equal(100m, result.CompliancePercent);
    }

    [Fact]
    public async Task ARevokedCredentialIsNotCompliant_EvenWithYearsLeftOnIt()
    {
        // The other half of the definition, and a must-not-regress: adding a date test must not turn the
        // status test into decoration. A revoked licence with a future expiry is not usable.
        var credential = AddVerifiedCredential("LIC-REVOKED", _today.AddYears(2));

        var tracked = _fixture.DbContext.Credentials.Single(c => c.Id == credential.Id);
        tracked.Revoke();
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Compliance();

        Assert.Equal(1, result.TotalCredentials);
        Assert.Equal(0, result.CompliantCredentials);
        Assert.Equal(0m, result.CompliancePercent);
    }
}
