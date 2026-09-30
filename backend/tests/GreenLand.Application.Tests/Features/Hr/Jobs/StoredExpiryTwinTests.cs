using GreenLand.Application.Features.Hr.Offers.Jobs;
using GreenLand.Application.Features.Hr.WorkAuthorizations.Jobs;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Hr.Jobs;

/// <summary>
/// The stored twins of a date condition, and which of them a sweep must advance (HIS-212).
///
/// <para>
/// <b>The measurement this task turned on.</b> <c>MarkExpired</c> is declared on <b>seven</b> entities and
/// exactly one had an automatic caller. The tempting fix is five more jobs. The right question is narrower:
/// does anything <i>query</i> the stored value — <b>and a query on its complement counts</b>. A
/// <c>Where(x =&gt; x.Status == Active)</c> asks this question just as much as <c>== Expired</c> does, and
/// counting occurrences of the <c>Expired</c> member will never show it.
/// </para>
///
/// <para>
/// <b>Two of the five earned a job. Three did not, for three different reasons</b>, and the reasons are the
/// deliverable as much as the code is — see the HIS-212 LOG entry for the per-entity table. This file holds
/// the two jobs' behaviour and, for the three refusals, the executable half of the evidence: the tests below
/// named <c>NoJob_</c> assert the facts the decisions rest on, so a later reader cannot quietly conclude that
/// four jobs were simply forgotten.
/// </para>
/// </summary>
public sealed class StoredExpiryTwinTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 15, 3, 0, 0, TimeSpan.Zero));

    private static readonly DateOnly Today = new(2026, 6, 15);

    private readonly Guid _employeeId;
    private readonly Guid _positionId;

    public StoredExpiryTwinTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Facility One", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        var employee = Employee.Create(
            "EMP1", PersonName.Create("Test", "Employee"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, employee);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _employeeId = employee.Id;
        _positionId = position.Id;
    }

    // ================ 1. WorkAuthorization — a job, because a lapsed permit read as Active =============

    private WorkAuthorizationExpiryJob WorkAuthorizationJob() =>
        new(_fixture.DbContext, _clock, NullLogger<WorkAuthorizationExpiryJob>.Instance);

    private async Task<Guid> WorkAuthorizationAsync(DateOnly? expirationDate, bool current = true)
    {
        var authorization = WorkAuthorization.Create(
            _employeeId, WorkAuthorizationType.WorkPermit, "WP-1", "Ministry of Labour",
            sponsorName: null, issueDate: new DateOnly(2024, 1, 1), expirationDate: expirationDate, notes: null);

        if (!current)
            authorization.MarkRenewed();

        _fixture.DbContext.Add(authorization);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return authorization.Id;
    }

    private async Task<WorkAuthorizationStatus> WorkAuthorizationStatusAsync(Guid id)
    {
        _fixture.DbContext.ChangeTracker.Clear();

        return await _fixture.DbContext.WorkAuthorizations.AsNoTracking()
            .Where(w => w.Id == id).Select(w => w.Status).SingleAsync();
    }

    [Fact]
    public async Task ALapsedWorkPermit_StopsReadingAsActive()
    {
        // The defect: GetDataQualityDashboard counts employees with NO current authorization whose
        // Status == Active, as a compliance finding. While a lapsed permit kept reading Active, that check
        // silently passed for someone whose right to work had expired -- the one thing it exists to catch.
        var id = await WorkAuthorizationAsync(Today.AddDays(-1));

        Assert.Equal(WorkAuthorizationStatus.Active, await WorkAuthorizationStatusAsync(id));

        await WorkAuthorizationJob().RunAsync(CancellationToken.None);

        Assert.Equal(WorkAuthorizationStatus.Expired, await WorkAuthorizationStatusAsync(id));
    }

    [Fact]
    public async Task AWorkPermitExpiringToday_IsLeftAlone()
    {
        // The boundary: a permit is valid through the whole of its final day, matching every sibling sweep
        // in the estate (ComplianceExceptionExpiryJob uses the same strict <).
        var id = await WorkAuthorizationAsync(Today);

        await WorkAuthorizationJob().RunAsync(CancellationToken.None);

        Assert.Equal(WorkAuthorizationStatus.Active, await WorkAuthorizationStatusAsync(id));
    }

    [Fact]
    public async Task AWorkPermitWithNoExpirationDate_IsLeftAlone()
    {
        // The column is nullable and an open-ended authorization is a real thing; a sweep that expired
        // everything with a null date would revoke the right to work of everyone who has it indefinitely.
        var id = await WorkAuthorizationAsync(expirationDate: null);

        await WorkAuthorizationJob().RunAsync(CancellationToken.None);

        Assert.Equal(WorkAuthorizationStatus.Active, await WorkAuthorizationStatusAsync(id));
    }

    [Fact]
    public async Task ASupersededWorkPermit_IsLeftAlone_EvenPastItsDate()
    {
        // IsCurrentVersion is in the filter because every consumer query has it. A superseded version's
        // status records what happened to it -- Renewed -- and overwriting that with Expired would lose the
        // fact that somebody renewed it.
        var id = await WorkAuthorizationAsync(Today.AddDays(-1), current: false);
        var before = await WorkAuthorizationStatusAsync(id);

        await WorkAuthorizationJob().RunAsync(CancellationToken.None);

        Assert.Equal(before, await WorkAuthorizationStatusAsync(id));
        Assert.NotEqual(WorkAuthorizationStatus.Expired, await WorkAuthorizationStatusAsync(id));
    }

    [Fact]
    public async Task TheWorkAuthorizationSweep_IsIdempotent()
    {
        var id = await WorkAuthorizationAsync(Today.AddDays(-1));

        await WorkAuthorizationJob().RunAsync(CancellationToken.None);
        await WorkAuthorizationJob().RunAsync(CancellationToken.None);

        Assert.Equal(WorkAuthorizationStatus.Expired, await WorkAuthorizationStatusAsync(id));
    }

    // ================ 2. Offer — a job, because an expired offer could still be accepted ===============

    private OfferExpiryJob OfferJob() => new(_fixture.DbContext, _clock, NullLogger<OfferExpiryJob>.Instance);

    private async Task<Guid> SentOfferAsync(DateOnly? expiryDate, bool send = true)
    {
        var candidate = Candidate.Create(
            "CAN-1", PersonName.Create("A", "Candidate"), "candidate@example.test", "0790000000",
            new DateOnly(1995, 1, 1), Gender.Female, nationality: null, nationalId: null, passportNumber: null,
            currentEmployer: null, currentJobTitle: null, currentSalary: null, expectedSalary: null,
            noticePeriodDays: null, availabilityDate: null, specialty: null, skillsSummary: null,
            licensesSummary: null, certificationsSummary: null, recruitmentSource: RecruitmentSource.JobBoard,
            referredByEmployeeId: null, notes: null);

        var requisition = RecruitmentRequisition.Create(
            "REQ-1", _positionId, RequisitionType.NewPosition, null, 1, "Ward is understaffed.",
            50000m, 4000m, 6000m, _employeeId, null, RequisitionPriority.Normal, null, RecruitmentChannel.JobBoard);

        var application = JobApplication.Create("APP-1", candidate.Id, requisition.Id, _clock.UtcNow.AddDays(-60));

        _fixture.DbContext.AddRange(candidate, requisition, application);
        await _fixture.DbContext.SaveChangesAsync();

        // The joining date has to be on or before the expiry date: Offer.Create refuses otherwise, and
        // CreateOfferCommandValidator enforces the same rule. Which sharpens the defect rather than
        // softening it -- an offer that is past its expiry date is one whose intended START DATE has also
        // passed, so accepting it would hire somebody with a start date in the past.
        var offer = Offer.Create(
            $"OFF-{Guid.NewGuid():N}"[..12], application.Id, _positionId, ContractType.Permanent, 1000m, null, null,
            joiningDate: (expiryDate ?? Today.AddDays(60)).AddDays(-30), probationMonths: 3, conditions: null,
            expiryDate: expiryDate);

        if (send)
        {
            offer.SubmitForApproval();
            offer.Approve(_employeeId, _clock.UtcNow.AddDays(-40));
            offer.Send(_clock.UtcNow.AddDays(-39));
        }

        _fixture.DbContext.Add(offer);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return offer.Id;
    }

    private async Task<OfferStatus> OfferStatusAsync(Guid id)
    {
        _fixture.DbContext.ChangeTracker.Clear();

        return await _fixture.DbContext.Offers.AsNoTracking()
            .Where(o => o.Id == id).Select(o => o.Status).SingleAsync();
    }

    [Fact]
    public async Task AnOfferPastItsExpiryDate_StopsReadingAsSent()
    {
        var id = await SentOfferAsync(Today.AddDays(-2));

        Assert.Equal(OfferStatus.Sent, await OfferStatusAsync(id));

        await OfferJob().RunAsync(CancellationToken.None);

        Assert.Equal(OfferStatus.Expired, await OfferStatusAsync(id));
    }

    [Fact]
    public async Task AndTheCandidateCanNoLongerAcceptIt_WhichIsTheRealConsequence()
    {
        // ExpiryDate was validated on creation and then never compared to a date anywhere -- carried into
        // DTOs and displayed, read as a rule by nothing. AcceptOffer gates on Status == Sent ALONE, so a
        // candidate could accept an offer months after it expired and be hired on its terms.
        //
        // This is why one sweep fixes several things: once the status moves, the existing Status == Sent
        // guards in AcceptOffer, DeclineOffer, ReviseOffer and WithdrawOffer all start giving the right
        // answer with no change to any of them.
        var id = await SentOfferAsync(Today.AddDays(-2));

        await OfferJob().RunAsync(CancellationToken.None);

        var offer = await _fixture.DbContext.Offers.SingleAsync(o => o.Id == id);

        Assert.Throws<InvalidOperationException>(() => offer.Accept(_clock.UtcNow, _clock.UtcNow));
    }

    [Fact]
    public async Task AnOfferStillInsideItsWindow_IsLeftAlone()
    {
        var id = await SentOfferAsync(Today.AddDays(14));

        await OfferJob().RunAsync(CancellationToken.None);

        Assert.Equal(OfferStatus.Sent, await OfferStatusAsync(id));
    }

    [Fact]
    public async Task AnOfferExpiringToday_IsLeftAlone()
    {
        var id = await SentOfferAsync(Today);

        await OfferJob().RunAsync(CancellationToken.None);

        Assert.Equal(OfferStatus.Sent, await OfferStatusAsync(id));
    }

    [Fact]
    public async Task AnOfferNeverSent_IsLeftAlone_EvenPastItsDate()
    {
        // MarkExpired refuses anything but Sent, and rightly: a draft that was never put in front of a
        // candidate did not expire, it was abandoned. A sweep that ignored that guard would throw on
        // every draft in the table and take the whole run down with it.
        var id = await SentOfferAsync(Today.AddDays(-2), send: false);

        await OfferJob().RunAsync(CancellationToken.None);

        Assert.Equal(OfferStatus.Draft, await OfferStatusAsync(id));
    }

    [Fact]
    public async Task TheOfferSweep_IsIdempotent()
    {
        var id = await SentOfferAsync(Today.AddDays(-2));

        await OfferJob().RunAsync(CancellationToken.None);
        await OfferJob().RunAsync(CancellationToken.None);

        Assert.Equal(OfferStatus.Expired, await OfferStatusAsync(id));
    }

    // ================ 3. The three refusals, with the evidence they rest on ============================

    [Fact]
    public void NoJob_APrivilegeGrantCannotHaveAnEndDateWHILEITISACTIVE_SoThereIsNothingToExpire()
    {
        // The finding that overturned this one, and it is bigger than the missing job.
        // IPhysicianClinicalStatusProvider's doc comment reads like a specification for a sweep: "an Active
        // grant whose EffectiveTo has already passed is reported as Expired -- nothing in this codebase yet
        // flips that status automatically via a background job (see PrivilegeHistory.MarkExpired, which is
        // currently dead: no command calls it)".
        //
        // But EffectiveTo is written by EXACTLY TWO methods -- Revoke and MarkExpired -- and both are
        // terminal. Create takes no end date, and ApprovePrivilegeRequestStageCommandHandler, the only
        // production creator, cannot supply one. So for every grant that is Active or Suspended, EffectiveTo
        // is NECESSARILY NULL: a sweep on "Active and past EffectiveTo" could never match a row, and the
        // read-time workaround that comment describes can never fire either.
        //
        // The real gap is that a clinical privilege has no expiry at all, which is a product decision about
        // re-credentialing rather than anything a sweep can fix. Recorded as a follow-up.
        var grant = PrivilegeHistory.Create(_employeeId, Guid.NewGuid(), null, new DateOnly(2024, 1, 1), null, null);

        Assert.Equal(PrivilegeGrantStatus.Active, grant.Status);
        Assert.Null(grant.EffectiveTo);

        // And the only two ways to set it both end the grant, so neither can produce the state a sweep
        // would look for.
        var revoked = PrivilegeHistory.Create(_employeeId, Guid.NewGuid(), null, new DateOnly(2024, 1, 1), null, null);
        revoked.Revoke(new DateOnly(2025, 1, 1));
        Assert.Equal(PrivilegeGrantStatus.Revoked, revoked.Status);

        var expired = PrivilegeHistory.Create(_employeeId, Guid.NewGuid(), null, new DateOnly(2024, 1, 1), null, null);
        expired.MarkExpired(new DateOnly(2025, 1, 1));
        Assert.Equal(PrivilegeGrantStatus.Expired, expired.Status);
        Assert.Equal(new DateOnly(2025, 1, 1), expired.EffectiveTo);
    }

    [Fact]
    public void NoJob_AQuotationsValidityIsAlreadyComputedAtReadTime()
    {
        // SupplierQuotationStatus is never COMPARED anywhere in production outside its own entity -- only
        // projected to a string for display. What consumers actually read is IsExpiredAsOf, which has four
        // production callers, including the procurement wizard, which excludes expired quotations from award
        // candidates. The read-time approach is not merely available here; it is fully adopted.
        //
        // So the stored twin is unqueried in both directions and the date condition is already answered
        // correctly everywhere it matters. A job would change a column nothing reads.
        var quotation = SupplierQuotation.Create(
            _ => "SQ-1", requestForQuotationId: Guid.NewGuid(), rfqVersion: 1, supplierId: Guid.NewGuid(),
            currency: "JOD", validFrom: new DateOnly(2026, 1, 1), validUntil: new DateOnly(2026, 6, 1),
            leadTimeDays: null, paymentTerms: null, deliveryTerms: null, taxPercent: null,
            discountPercent: null, supplierReference: null);

        Assert.True(quotation.IsExpiredAsOf(Today));
        Assert.False(quotation.IsExpiredAsOf(new DateOnly(2026, 6, 1)));

        // The stored status is untouched by the date, and nothing in production asks it about the date.
        Assert.NotEqual(SupplierQuotationStatus.Expired, quotation.Status);
    }

    [Fact]
    public async Task NoJob_ALapsedContractStaysActiveDELIBERATELY_BecauseFlippingItWouldStopSomebodysPay()
    {
        // The one where the tempting fix is actively dangerous, and the estate already documents its
        // position. GetDataQualityDashboard's own doc comment calls a contract past its EndDate that is
        // still Active "a real data-integrity smell ... a contract that has already lapsed WITHOUT ANYONE
        // UPDATING ITS STATUS" -- so the status is meant to be advanced by a person, and the dashboard
        // exists to find the ones nobody has acted on. An automatic sweep would empty that check by
        // construction and the HR officer would never learn the contract had lapsed.
        //
        // And PayrollCalculationRunner reads `Status == ContractStatus.Active` to find the contract whose
        // BaseSalary it pays. Flipping the status on a schedule would silently stop somebody's salary,
        // which is a far worse outcome than the imprecision it fixes.
        var contract = EmploymentContract.Create(
            "CON-1", _employeeId, _positionId, ContractType.FixedTerm,
            startDate: new DateOnly(2025, 1, 1), endDate: Today.AddDays(-1),
            probationMonths: 3, noticePeriodDays: 30, baseSalary: 1000m, allowancesTotal: null,
            workHoursPerWeek: null, clauses: null);
        contract.Activate();

        _fixture.DbContext.Add(contract);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // Still Active, past its end date, on purpose. This test exists so that a later reader looking for
        // "why is there no ContractExpiryJob" finds the answer instead of adding one.
        var stored = await _fixture.DbContext.EmploymentContracts.AsNoTracking().SingleAsync();

        Assert.Equal(ContractStatus.Active, stored.Status);
        Assert.True(stored.EndDate < Today);
    }

    public void Dispose() => _fixture.Dispose();
}
