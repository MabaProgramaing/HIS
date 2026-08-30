using GreenLand.Application.Features.Hr.Applications.Commands.HireCandidate;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.Applications;

/// <summary>
/// First test coverage for <see cref="HireCandidateCommandHandler"/> -- confirmed via grep to have had
/// none before this file. The P1 gap-analysis finding "no candidate-to-employee conversion, accepted
/// offers require full manual re-entry" turned out to be stale: this handler already does exactly that
/// (maps <see cref="Candidate"/> fields straight into <see cref="Employee.Create"/>, wired end to end to
/// a real "Hire Candidate" form on the application detail page) -- it was simply never tested, which is
/// the actual gap this file closes.
/// </summary>
public sealed class HireCandidateCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly Guid _positionId;
    private readonly Guid _managerId;

    public HireCandidateCommandHandlerTests()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var position = Position.Create("POS-HIRE", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        var managerPosition = Position.Create("POS-MGR", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);
        managerPosition.MarkFilled();
        var manager = Employee.Create(
            "MGR-0001", PersonName.Create("Manager", "One"), Gender.Female, new DateOnly(1980, 1, 1),
            new DateOnly(2015, 1, 1), EmployeeType.FullTime, managerPosition.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, job, orgUnit, position, managerPosition, manager);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _positionId = position.Id;
        _managerId = manager.Id;
    }

    private HireCandidateCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private (Candidate Candidate, JobApplication Application) CreatePendingApplication(Gender? gender = Gender.Female, DateOnly? dateOfBirth = null)
    {
        var candidate = Candidate.Create(
            "CAN-HIRE", PersonName.Create("New", "Hire"), "new.hire@example.com", "0791111111",
            dateOfBirth ?? new DateOnly(1995, 1, 1), gender, nationality: null, nationalId: "9990001111", passportNumber: null,
            currentEmployer: null, currentJobTitle: null, currentSalary: null, expectedSalary: null, noticePeriodDays: null,
            availabilityDate: null, specialty: null, skillsSummary: null, licensesSummary: null, certificationsSummary: null,
            recruitmentSource: RecruitmentSource.JobBoard, referredByEmployeeId: null, notes: null);

        var requisition = RecruitmentRequisition.Create(
            "REQ-HIRE", _positionId, RequisitionType.NewPosition, null, 1, "Ward is understaffed.",
            50000m, 4000m, 6000m, _managerId, null, RequisitionPriority.Normal, null, RecruitmentChannel.JobBoard);

        var application = JobApplication.Create("APP-HIRE", candidate.Id, requisition.Id, DateTimeOffset.UtcNow);

        _fixture.DbContext.AddRange(candidate, requisition, application);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return (candidate, application);
    }

    private Offer CreateAcceptedOffer(Guid applicationId)
    {
        var offer = Offer.Create(
            "OFR-HIRE", applicationId, _positionId, ContractType.Permanent, 5000m, null, null,
            new DateOnly(2026, 3, 1), 3, null, null);
        offer.SubmitForApproval();
        offer.Approve(_managerId, DateTimeOffset.UtcNow);
        offer.Send(DateTimeOffset.UtcNow);
        offer.Accept(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);

        _fixture.DbContext.Offers.Add(offer);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        return offer;
    }

    [Fact]
    public async Task Handle_AcceptedOfferAndClearedChecks_CreatesEmployeeAndMarksApplicationHired()
    {
        var (candidate, application) = CreatePendingApplication();
        CreateAcceptedOffer(application.Id);

        var result = await CreateHandler().Handle(
            new HireCandidateCommand(application.Id, "EMP-HIRE-1", EmployeeType.FullTime, new DateOnly(2026, 3, 1), 1.0m, _managerId),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? $"{result.FirstError.Code}: {result.FirstError.Message}" : null);

        var employee = _fixture.DbContext.Employees.AsNoTracking().Single(e => e.Id == result.Value);
        Assert.Equal(candidate.NationalId, employee.NationalId);
        Assert.Equal(candidate.Email, employee.PersonalEmail);
        Assert.Equal(_positionId, employee.CurrentPositionId);

        var reloadedApplication = _fixture.DbContext.JobApplications.AsNoTracking().Single(a => a.Id == application.Id);
        Assert.Equal(ApplicationStage.Hired, reloadedApplication.Stage);
        Assert.Equal(result.Value, reloadedApplication.HiredEmployeeId);

        var reloadedPosition = _fixture.DbContext.Positions.AsNoTracking().Single(p => p.Id == _positionId);
        Assert.Equal(PositionStatus.Filled, reloadedPosition.Status);
    }

    [Fact]
    public async Task Handle_NoAcceptedOffer_Fails()
    {
        var (_, application) = CreatePendingApplication();

        var result = await CreateHandler().Handle(
            new HireCandidateCommand(application.Id, "EMP-HIRE-2", EmployeeType.FullTime, new DateOnly(2026, 3, 1), 1.0m, _managerId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Application.NoAcceptedOffer", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_CandidateMissingGenderAndDateOfBirth_Fails()
    {
        var (_, application) = CreatePendingApplication(gender: null);
        CreateAcceptedOffer(application.Id);

        var result = await CreateHandler().Handle(
            new HireCandidateCommand(application.Id, "EMP-HIRE-3", EmployeeType.FullTime, new DateOnly(2026, 3, 1), 1.0m, _managerId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Candidate.IncompleteProfile", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_PreEmploymentCheckNotClearedForHire_Fails()
    {
        var (_, application) = CreatePendingApplication();
        CreateAcceptedOffer(application.Id);

        var check = PreEmploymentCheck.Create(application.Id, PreEmploymentCheckType.BackgroundCheck);
        _fixture.DbContext.PreEmploymentChecks.Add(check);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new HireCandidateCommand(application.Id, "EMP-HIRE-4", EmployeeType.FullTime, new DateOnly(2026, 3, 1), 1.0m, _managerId),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Application.PreEmploymentChecksIncomplete", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
