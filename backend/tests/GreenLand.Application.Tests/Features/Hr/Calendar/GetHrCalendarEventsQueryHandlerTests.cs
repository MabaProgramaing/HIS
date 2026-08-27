using GreenLand.Application.Features.Hr.Calendar;
using GreenLand.Application.Features.Hr.Calendar.Queries.GetHrCalendarEvents;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Calendar;

/// <summary>
/// Exercises <see cref="GetHrCalendarEventsQueryHandler"/> against a real (SQLite in-memory)
/// ApplicationDbContext with one seeded row per spec §104 source category, all landing inside the same
/// June 2026 window and the same facility -- proving the handler actually unions live rows from all 9 real
/// tables rather than a stored/duplicated calendar table.
/// </summary>
public sealed class GetHrCalendarEventsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture;
    private readonly Guid _facilityId;

    private readonly Guid _holidayId;
    private readonly Guid _payrollRunId;
    private readonly Guid _rosterPeriodId;
    private readonly Guid _trainingSessionId;
    private readonly Guid _interviewId;
    private readonly Guid _contractId;
    private readonly Guid _credentialId;
    private readonly Guid _performanceCycleId;
    private readonly Guid _probationRecordId;

    private static readonly DateOnly WindowStart = new(2026, 6, 1);
    private static readonly DateOnly WindowEnd = new(2026, 6, 30);

    public GetHrCalendarEventsQueryHandlerTests()
    {
        _fixture = new SqliteInMemoryFixture();

        var organization = Organization.Create("ORGCAL", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FACCAL", "Calendar Test Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JFCAL", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OUCAL", "ICU", OrgUnitType.Department);
        var job = Job.Create("ICU-RN-CAL", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POSCAL", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position);
        _fixture.DbContext.SaveChanges();

        var employee = Employee.Create(
            "EMPCAL", PersonName.Create("Nadia", "Kassem"), Gender.Female, new DateOnly(1990, 1, 1),
            new DateOnly(2020, 1, 1), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.Employees.Add(employee);
        _fixture.DbContext.SaveChanges();

        _facilityId = facility.Id;

        var holiday = PublicHoliday.Create(facility.Id, new DateOnly(2026, 6, 10), "Calendar Test Holiday", HolidayType.Public);
        _fixture.DbContext.PublicHolidays.Add(holiday);
        _holidayId = holiday.Id;

        var payrollRun = PayrollRun.Create(
            "PR-CAL-1", facility.Id, PayrollRunType.Regular, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 15), null);
        _fixture.DbContext.PayrollRuns.Add(payrollRun);
        _payrollRunId = payrollRun.Id;

        var rosterPeriod = RosterPeriod.Create(orgUnit.Id, new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 11));
        rosterPeriod.SubmitForReview();
        rosterPeriod.SubmitForApproval();
        rosterPeriod.Publish(DateTimeOffset.UtcNow);
        _fixture.DbContext.RosterPeriods.Add(rosterPeriod);
        _rosterPeriodId = rosterPeriod.Id;

        var course = TrainingCourse.Create(
            "BLS-CAL", "Basic Life Support", TrainingCategory.Mandatory, null, 8m, true, 24, null, null, null, facility.Id);
        _fixture.DbContext.TrainingCourses.Add(course);
        _fixture.DbContext.SaveChanges();

        var session = TrainingSession.Create(
            course.Id, TrainingDeliveryMode.Classroom, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 12), "Main Hall", null, 20, null);
        _fixture.DbContext.TrainingSessions.Add(session);
        _trainingSessionId = session.Id;

        var candidate = Candidate.Create(
            candidateNumber: "CANDCAL",
            name: PersonName.Create("Omar", "Saleh"),
            email: "omar.saleh@example.com",
            phone: null, dateOfBirth: null, gender: null, nationality: null, nationalId: null, passportNumber: null,
            currentEmployer: null, currentJobTitle: null, currentSalary: null, expectedSalary: null, noticePeriodDays: null,
            availabilityDate: null, specialty: null, skillsSummary: null, licensesSummary: null, certificationsSummary: null,
            recruitmentSource: RecruitmentSource.Website, referredByEmployeeId: null, notes: null);
        _fixture.DbContext.Candidates.Add(candidate);

        var requisition = RecruitmentRequisition.Create(
            requisitionNumber: "REQ-CAL-1",
            positionId: position.Id,
            requisitionType: RequisitionType.NewPosition,
            replacementEmployeeId: null,
            vacancyCount: 1,
            justification: "Backfill for calendar test",
            budget: null, expectedSalaryMin: null, expectedSalaryMax: null,
            hiringManagerId: employee.Id, recruiterId: null,
            priority: RequisitionPriority.Normal, requiredHireDate: null, recruitmentChannel: RecruitmentChannel.Internal);
        _fixture.DbContext.RecruitmentRequisitions.Add(requisition);
        _fixture.DbContext.SaveChanges();

        var application = JobApplication.Create("APP-CAL-1", candidate.Id, requisition.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.JobApplications.Add(application);
        _fixture.DbContext.SaveChanges();

        var interview = Interview.Create(
            application.Id, InterviewType.Hr, new DateTimeOffset(2026, 6, 15, 14, 0, 0, TimeSpan.Zero), 60, "Room 1", null, null);
        _fixture.DbContext.Interviews.Add(interview);
        _interviewId = interview.Id;

        var contract = EmploymentContract.Create(
            "C-CAL-1", employee.Id, position.Id, ContractType.FixedTerm, new DateOnly(2025, 6, 1), new DateOnly(2026, 6, 20),
            probationMonths: 3, noticePeriodDays: 30, baseSalary: 5000m, allowancesTotal: null, workHoursPerWeek: 40, clauses: null);
        contract.Activate();
        _fixture.DbContext.EmploymentContracts.Add(contract);
        _contractId = contract.Id;

        var credential = Credential.Create(
            employee.Id, CredentialCategory.Bls, "BLS-0001", "American Heart Association", null,
            new DateOnly(2024, 6, 1), new DateOnly(2026, 6, 20), null, null);
        credential.SubmitForVerification();
        credential.MarkVerified("QA Reviewer", DateTimeOffset.UtcNow, null, null, true);
        _fixture.DbContext.Credentials.Add(credential);
        _credentialId = credential.Id;

        var cycle = PerformanceReviewCycle.Create(
            "2026 Mid-Year Review", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), 25m, 25m, 25m, 25m);
        _fixture.DbContext.PerformanceReviewCycles.Add(cycle);
        _performanceCycleId = cycle.Id;

        var probationRecord = ProbationRecord.Create(employee.Id, contract.Id, new DateOnly(2026, 3, 20), 3);
        _fixture.DbContext.ProbationRecords.Add(probationRecord);
        _probationRecordId = probationRecord.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ReturnsOneRealEventPerCategory_ForTheRequestedWindow()
    {
        var handler = new GetHrCalendarEventsQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetHrCalendarEventsQuery(WindowStart, WindowEnd), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var events = result.Value;

        Assert.Equal(9, events.Count);
        Assert.Equal(HrCalendarEventCategory.All.OrderBy(c => c), events.Select(e => e.Category).Distinct().OrderBy(c => c));

        AssertEvent(events, HrCalendarEventCategory.PublicHoliday, _holidayId, new DateOnly(2026, 6, 10), null);
        AssertEvent(events, HrCalendarEventCategory.PayrollPeriod, _payrollRunId, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 15));
        AssertEvent(events, HrCalendarEventCategory.RosterPeriod, _rosterPeriodId, new DateOnly(2026, 6, 5), new DateOnly(2026, 6, 11));
        AssertEvent(events, HrCalendarEventCategory.Training, _trainingSessionId, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 12));
        AssertEvent(events, HrCalendarEventCategory.Interview, _interviewId, new DateOnly(2026, 6, 15), null);
        AssertEvent(events, HrCalendarEventCategory.ContractExpiration, _contractId, new DateOnly(2026, 6, 20), null);
        AssertEvent(events, HrCalendarEventCategory.CredentialExpiration, _credentialId, new DateOnly(2026, 6, 20), null);
        AssertEvent(events, HrCalendarEventCategory.PerformanceCycle, _performanceCycleId, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30));
        AssertEvent(events, HrCalendarEventCategory.ProbationReview, _probationRecordId, new DateOnly(2026, 6, 20), null);

        Assert.All(events, e => Assert.False(string.IsNullOrWhiteSpace(e.Title)));
        Assert.DoesNotContain(events, e => e.Title.Contains("(unknown)") || e.Title == e.Category);
    }

    [Fact]
    public async Task Handle_CategoriesFilter_ReturnsOnlyTheRequestedCategories()
    {
        var handler = new GetHrCalendarEventsQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(
            new GetHrCalendarEventsQuery(WindowStart, WindowEnd, Categories: [HrCalendarEventCategory.PublicHoliday, HrCalendarEventCategory.Training]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.All(result.Value, e => Assert.Contains(e.Category, new[] { HrCalendarEventCategory.PublicHoliday, HrCalendarEventCategory.Training }));
    }

    [Fact]
    public async Task Handle_FacilityFilter_ExcludesFacilityScopedEventsFromAnotherFacility_ButKeepsGlobalPerformanceCycle()
    {
        var otherOrganization = Organization.Create("ORGCAL2", "Another Health System");
        var otherFacility = Facility.Create(otherOrganization.Id, "FACCAL2", "Other Hospital", FacilityType.Hospital);
        _fixture.DbContext.AddRange(otherOrganization, otherFacility);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetHrCalendarEventsQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetHrCalendarEventsQuery(WindowStart, WindowEnd, otherFacility.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var events = result.Value;

        Assert.Single(events);
        Assert.Equal(HrCalendarEventCategory.PerformanceCycle, events[0].Category);
        Assert.Null(events[0].FacilityId);
    }

    [Fact]
    public async Task Handle_FacilityFilter_MatchingFacility_ReturnsEveryEvent()
    {
        var handler = new GetHrCalendarEventsQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetHrCalendarEventsQuery(WindowStart, WindowEnd, _facilityId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(9, result.Value.Count);
    }

    private static void AssertEvent(
        IReadOnlyList<Application.Features.Hr.Calendar.DTOs.HrCalendarEventDto> events,
        string category, Guid referenceEntityId, DateOnly expectedDate, DateOnly? expectedEndDate)
    {
        var match = Assert.Single(events, e => e.Category == category);
        Assert.Equal(referenceEntityId, match.ReferenceEntityId);
        Assert.Equal(expectedDate, match.Date);
        Assert.Equal(expectedEndDate, match.EndDate);
    }

    public void Dispose() => _fixture.Dispose();
}
