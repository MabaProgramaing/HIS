using GreenLand.Application.Features.Pharmacy.Formulary;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// The formulary committee cycle (spec §6; HIS-117).
///
/// <para>
/// Built on the <b>shared</b> committee model in HR — a Pharmacy &amp; Therapeutics committee is a
/// <c>Committee</c> row and its meetings are <c>CommitteeMeeting</c> rows. What this task adds is the
/// pharmacy half: an agenda built from open formulary requests, and a decision that actually
/// <b>writes the formulary entry</b> rather than producing minutes nobody acted on.
/// </para>
/// </summary>
public class FormularyCommitteeTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    private BuildFormularyAgendaCommandHandler BuildAgenda() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private RecordFormularyCommitteeDecisionCommandHandler Decide() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private SetFormularyAgendaItemStatusCommandHandler SetStatus() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private FormularyCommitteeMeetingsQueryHandler Meetings() => new(_fixture.DbContext);

    // ---- The agenda ------------------------------------------------------------------------------

    /// <summary>
    /// The agenda is built from the requests rather than typed. A request that never reached an
    /// agenda is the failure this exists to prevent.
    /// </summary>
    [Fact]
    public async Task TheAgenda_IsBuiltFromOpenFormularyRequests()
    {
        var world = await BuildWorldAsync();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Formulary);
        await AddRequestAsync(world, PharmacyAuthorizationStatus.PendingExternalApproval, FormularyStatus.Restricted, second: true);

        var built = await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);

        Assert.True(built.IsSuccess);
        Assert.Equal(2, built.Value);

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Meetings().Handle(new FormularyCommitteeMeetingsQuery(), CancellationToken.None);

        var meeting = Assert.Single(result.Value);
        Assert.Equal("Pharmacy & Therapeutics", meeting.CommitteeName);
        Assert.Equal(2, meeting.AgendaItemCount);
        Assert.Equal(2, meeting.OpenAgendaItemCount);
        Assert.False(meeting.HasMinutes);
        Assert.All(meeting.Agenda, i => Assert.Equal(CommitteeAgendaItemStatus.Pending, i.Status));
    }

    /// <summary>
    /// The agenda is built from requests that are still open. One already decided is not tabled
    /// again, which is what stops a committee re-opening its own settled business.
    ///
    /// <para>
    /// The other half of the same predicate -- that a patient-level request is not the committee's
    /// business at all -- is enforced in the same query and is not exercised here: the domain
    /// requires a patient-level request to name the pharmacy order it is about, and building a real
    /// order would drag a medication order and a patient into a governance test for no extra
    /// confidence.
    /// </para>
    /// </summary>
    [Fact]
    public async Task ARequestThatIsAlreadyDecided_IsNotTabled()
    {
        var world = await BuildWorldAsync();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Formulary);
        await AddRequestAsync(world, PharmacyAuthorizationStatus.Approved, FormularyStatus.Restricted, second: true);

        var built = await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);

        Assert.Equal(1, built.Value);
    }

    /// <summary>Building the agenda twice does not table the same request twice.</summary>
    [Fact]
    public async Task BuildingTheAgendaAgain_AddsOnlyWhatIsNew()
    {
        var world = await BuildWorldAsync();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Formulary);

        Assert.Equal(1, (await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None)).Value);
        _fixture.DbContext.ChangeTracker.Clear();

        // Nothing new: the same request is already on the agenda.
        Assert.Equal(0, (await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None)).Value);
        _fixture.DbContext.ChangeTracker.Clear();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Restricted, second: true);

        Assert.Equal(1, (await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None)).Value);

        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal(2, await _fixture.DbContext.CommitteeAgendaItems.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task AMeetingThatHasBeenHeld_TakesNoMoreAgendaItems()
    {
        var world = await BuildWorldAsync(markHeld: true);

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Formulary);

        var built = await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);

        Assert.True(built.IsFailure);
        Assert.Equal("CommitteeMeeting.NotScheduled", built.FirstError.Code);
    }

    // ---- The decision writes the formulary -------------------------------------------------------

    /// <summary>
    /// The load-bearing test. A committee decision that did not change the formulary would be minutes
    /// nobody acted on; the two halves are one act.
    /// </summary>
    [Fact]
    public async Task ApprovingAnItem_WritesTheFormularyEntryWithItsEffectiveDate()
    {
        var world = await BuildWorldAsync();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Restricted);
        await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var itemId = await FirstAgendaItemIdAsync();
        var effective = new DateOnly(2026, 7, 1);

        var decided = await Decide().Handle(
            new RecordFormularyCommitteeDecisionCommand(
                itemId, CommitteeDecisionOutcome.Approved, "Added as restricted to ID approval.",
                FormularyStatus.Restricted, effective, RequiresApproval: true,
                RationaleNotes: "Resistance data reviewed."),
            CancellationToken.None);

        Assert.True(decided.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var entry = await _fixture.DbContext.FormularyEntries.AsNoTracking()
            .FirstAsync(e => e.MedicationConceptId == world.ConceptId);

        Assert.Equal(FormularyStatus.Restricted, entry.Status);
        Assert.Equal(effective, entry.EffectiveFrom);
        Assert.True(entry.RequiresApproval);
        Assert.Equal(decided.Value.ToString(), entry.DecisionReference);
        Assert.Equal(_currentUser.UserId, entry.DecidedByUserId);

        // The decision, the agenda item and the request all moved together.
        var decision = await _fixture.DbContext.CommitteeDecisions.AsNoTracking().FirstAsync(d => d.Id == decided.Value);
        Assert.Equal("PharmacyAuthorizationRequest", decision.CaseReferenceType);
        Assert.Equal(world.RequestId, decision.CaseReferenceId);
        Assert.Equal(world.EmployeeId, decision.RecordedByEmployeeId);

        var item = await _fixture.DbContext.CommitteeAgendaItems.AsNoTracking().FirstAsync(i => i.Id == itemId);
        Assert.Equal(CommitteeAgendaItemStatus.Decided, item.Status);
        Assert.Equal(decided.Value, item.CommitteeDecisionId);

        var request = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().FirstAsync(r => r.Id == world.RequestId);
        Assert.Equal(PharmacyAuthorizationStatus.Approved, request.Status);
    }

    /// <summary>
    /// The second decision supersedes the first and closes it the day before — the effective dating
    /// the repo already built, so a prior order keeps the status that was in force when it was placed.
    /// </summary>
    [Fact]
    public async Task ASecondDecision_SupersedesTheFirstAndClosesItTheDayBefore()
    {
        var world = await BuildWorldAsync();

        // An entry is already in force.
        _fixture.DbContext.FormularyEntries.Add(FormularyEntry.Create(
            world.ConceptId, FormularyStatus.Formulary, new DateOnly(2026, 1, 1)));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.NonFormulary);
        await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var effective = new DateOnly(2026, 8, 1);

        var decided = await Decide().Handle(
            new RecordFormularyCommitteeDecisionCommand(
                await FirstAgendaItemIdAsync(), CommitteeDecisionOutcome.Approved,
                "Removed from formulary.", FormularyStatus.NonFormulary, effective),
            CancellationToken.None);

        Assert.True(decided.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var entries = await _fixture.DbContext.FormularyEntries.AsNoTracking()
            .Where(e => e.MedicationConceptId == world.ConceptId)
            .ToListAsync();

        Assert.Equal(2, entries.Count);

        var original = entries.Single(e => e.Version == 1);
        var next = entries.Single(e => e.Version == 2);

        Assert.Equal(effective.AddDays(-1), original.EffectiveTo);
        Assert.Equal(FormularyStatus.NonFormulary, next.Status);
        Assert.Equal(original.Id, next.SupersedesEntryId);

        // The old one is still in force the day before, and the new one the day after.
        Assert.True(original.IsInForceOn(effective.AddDays(-1)));
        Assert.True(next.IsInForceOn(effective));
    }

    /// <summary>A rejection decides the request and leaves the formulary alone.</summary>
    [Fact]
    public async Task RejectingAnItem_RejectsTheRequestAndWritesNoFormularyEntry()
    {
        var world = await BuildWorldAsync();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Formulary);
        await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var decided = await Decide().Handle(
            new RecordFormularyCommitteeDecisionCommand(
                await FirstAgendaItemIdAsync(), CommitteeDecisionOutcome.Rejected, "Insufficient evidence of benefit."),
            CancellationToken.None);

        Assert.True(decided.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(await _fixture.DbContext.FormularyEntries.AsNoTracking().ToListAsync());

        var request = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().FirstAsync(r => r.Id == world.RequestId);
        Assert.Equal(PharmacyAuthorizationStatus.Rejected, request.Status);
    }

    /// <summary>
    /// Deferring is a real outcome, not a failure to decide: the request stays open so the item can
    /// be tabled again at the next meeting.
    /// </summary>
    [Fact]
    public async Task DeferringAnItem_RecordsTheDecisionAndLeavesTheRequestOpen()
    {
        var world = await BuildWorldAsync();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Formulary);
        await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var decided = await Decide().Handle(
            new RecordFormularyCommitteeDecisionCommand(
                await FirstAgendaItemIdAsync(), CommitteeDecisionOutcome.Deferred, "Awaiting a cost analysis."),
            CancellationToken.None);

        Assert.True(decided.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(await _fixture.DbContext.FormularyEntries.AsNoTracking().ToListAsync());

        var request = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().FirstAsync(r => r.Id == world.RequestId);
        Assert.Equal(PharmacyAuthorizationStatus.Submitted, request.Status);
    }

    /// <summary>An approval that does not say what the formulary becomes is not a decision anybody can act on.</summary>
    [Fact]
    public async Task ApprovingWithoutAStatusOrADate_IsRefused()
    {
        var world = await BuildWorldAsync();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Formulary);
        await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var validator = new RecordFormularyCommitteeDecisionCommandValidator();

        var result = validator.Validate(new RecordFormularyCommitteeDecisionCommand(
            await FirstAgendaItemIdAsync(), CommitteeDecisionOutcome.Approved, "Approved."));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("what the status becomes"));
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("when it takes effect"));
    }

    /// <summary>A committee does not decide the same case twice at the same meeting.</summary>
    [Fact]
    public async Task DecidingTheSameItemTwice_IsRefused()
    {
        var world = await BuildWorldAsync();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Formulary);
        await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var itemId = await FirstAgendaItemIdAsync();

        await Decide().Handle(
            new RecordFormularyCommitteeDecisionCommand(
                itemId, CommitteeDecisionOutcome.Approved, "Added.", FormularyStatus.Formulary, new DateOnly(2026, 7, 1)),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var second = await Decide().Handle(
            new RecordFormularyCommitteeDecisionCommand(
                itemId, CommitteeDecisionOutcome.Rejected, "Changed our minds."),
            CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("CommitteeAgendaItem.AlreadyDecided", second.FirstError.Code);
    }

    /// <summary>
    /// The shared model attributes a decision to a member of staff, not to a user account. An
    /// account with no employee record is told so rather than having the decision recorded
    /// anonymously.
    /// </summary>
    [Fact]
    public async Task AnAccountWithNoEmployeeRecord_CannotRecordACommitteeDecision()
    {
        var world = await BuildWorldAsync();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Formulary);
        await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        _currentUser.UserId = Guid.NewGuid();

        var decided = await Decide().Handle(
            new RecordFormularyCommitteeDecisionCommand(
                await FirstAgendaItemIdAsync(), CommitteeDecisionOutcome.Approved,
                "Added.", FormularyStatus.Formulary, new DateOnly(2026, 7, 1)),
            CancellationToken.None);

        Assert.True(decided.IsFailure);
        Assert.Equal("CommitteeDecision.NoEmployeeRecord", decided.FirstError.Code);
    }

    [Fact]
    public async Task WithdrawingAnItem_TakesItOffTheAgendaWithoutDecidingIt()
    {
        var world = await BuildWorldAsync();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Formulary);
        await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var itemId = await FirstAgendaItemIdAsync();

        var withdrawn = await SetStatus().Handle(
            new SetFormularyAgendaItemStatusCommand(itemId, Withdraw: true, "Settled outside the committee."),
            CancellationToken.None);

        Assert.True(withdrawn.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var item = await _fixture.DbContext.CommitteeAgendaItems.AsNoTracking().FirstAsync(i => i.Id == itemId);
        Assert.Equal(CommitteeAgendaItemStatus.Withdrawn, item.Status);
        Assert.Null(item.CommitteeDecisionId);
    }

    // ---- The minutes -----------------------------------------------------------------------------

    /// <summary>
    /// The minutes are a HIS-092 attachment owned by the meeting and classified as a formulary
    /// decision — a classification that already existed and already said "minutes".
    /// </summary>
    [Fact]
    public async Task AMeetingWithMinutesAttached_SaysSo()
    {
        var world = await BuildWorldAsync();

        await AddRequestAsync(world, PharmacyAuthorizationStatus.Submitted, FormularyStatus.Formulary);
        await BuildAgenda().Handle(new BuildFormularyAgendaCommand(world.MeetingId), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        _fixture.DbContext.PharmacyAttachments.Add(PharmacyAttachment.Create(
            PharmacyAttachmentOwner.CommitteeMeeting,
            world.MeetingId,
            PharmacyAttachmentClassification.FormularyDecision,
            "minutes-2026-06.pdf",
            "application/pdf",
            2048,
            new string('a', 64),
            "local",
            "minutes/2026-06.pdf",
            _currentUser.UserId!.Value,
            _clock.UtcNow));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Meetings().Handle(new FormularyCommitteeMeetingsQuery(), CancellationToken.None);

        Assert.True(Assert.Single(result.Value).HasMinutes);
    }

    // ---- Helpers ---------------------------------------------------------------------------------

    private async Task<Guid> FirstAgendaItemIdAsync() =>
        await _fixture.DbContext.CommitteeAgendaItems.AsNoTracking()
            .OrderBy(i => i.DisplayOrder)
            .Select(i => i.Id)
            .FirstAsync();

    private async Task AddRequestAsync(
        World world,
        PharmacyAuthorizationStatus status,
        FormularyStatus? requested,
        bool second = false,
        PharmacyAuthorizationKind kind = PharmacyAuthorizationKind.FormularyChange)
    {
        var request = PharmacyAuthorizationRequest.Create(
            kind,
            world.RequesterUserId,
            _clock.UtcNow.AddDays(second ? -1 : -5),
            medicationConceptId: second ? world.SecondConceptId : world.ConceptId,
            rationaleNote: "Requested for review.",
            requestedFormularyStatus: requested);

        request.Submit(_clock.UtcNow.AddDays(second ? -1 : -5));

        if (status is PharmacyAuthorizationStatus.PendingExternalApproval)
            request.MarkPendingExternalApproval(Guid.NewGuid(), "corr-1", _clock.UtcNow);

        if (status is PharmacyAuthorizationStatus.Approved)
            request.Approve(_clock.UtcNow, world.ChairUserId, "Decided at an earlier meeting.");

        _fixture.DbContext.PharmacyAuthorizationRequests.Add(request);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        if (!second)
            world.RequestId = request.Id;
    }

    private async Task<World> BuildWorldAsync(bool markHeld = false)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "chair", "hash", PersonName.Create("Chris", "Chair"), ContactInfo.Create("chair@example.test"));

        // A separate requester, because the domain refuses to let the person who raised a request
        // decide it -- and a committee chair deciding their own submission is exactly what that rule
        // exists to stop.
        var requester = AppUser.Create(
            "requester", "hash", PersonName.Create("Robin", "Request"), ContactInfo.Create("requester@example.test"));

        _fixture.DbContext.AppUsers.AddRange(pharmacist, requester);
        await _fixture.DbContext.SaveChangesAsync();

        _currentUser.UserId = pharmacist.Id;

        // A committee decision is attributed to a member of staff, so the chair is an employee
        // linked to the user account.
        var employee = await SeedEmployeeAsync(pharmacist.Id);

        var committee = Committee.Create("Pharmacy & Therapeutics", "Governs the formulary.");
        _fixture.DbContext.Committees.Add(committee);
        await _fixture.DbContext.SaveChangesAsync();

        var meeting = CommitteeMeeting.Create(committee.Id, _clock.UtcNow.AddDays(1), quorumRequired: 3);

        if (markHeld)
            meeting.MarkHeld();

        _fixture.DbContext.CommitteeMeetings.Add(meeting);

        var concept = MedicationConcept.Create("VANC", "Vancomycin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        var second = MedicationConcept.Create("LINE", "Linezolid 600 mg", catalogs.DoseFormId, catalogs.RouteId);

        _fixture.DbContext.MedicationConcepts.AddRange(concept, second);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(committee.Id, meeting.Id, concept.Id, second.Id, requester.Id, pharmacist.Id, employee);
    }

    /// <summary>
    /// The smallest employee the foreign keys will accept, following the chain
    /// OpenEncounterCommandHandlerTests already walks. The committee model is HR's, and a decision
    /// points at a real member of staff rather than at a login -- which is the point, not an
    /// inconvenience: a governance decision is made by somebody the hospital employs.
    /// </summary>
    private async Task<Guid> SeedEmployeeAsync(Guid appUserId)
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Pharmacy");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "Pharmacy", OrgUnitType.Department);
        var job = Job.Create("PHARM", "Pharmacist", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        var employee = Employee.Create(
            "EMP1", PersonName.Create("Chris", "Chair"), Gender.Female, new DateOnly(1985, 1, 1),
            new DateOnly(2015, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        employee.LinkAppUser(appUserId);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return employee.Id;
    }

    private sealed record World(
        Guid CommitteeId,
        Guid MeetingId,
        Guid ConceptId,
        Guid SecondConceptId,
        Guid RequesterUserId,
        Guid ChairUserId,
        Guid EmployeeId)
    {
        public Guid RequestId { get; set; }
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
