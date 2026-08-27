using GreenLand.Application.Features.Hr.Dashboards.Queries.GetComplianceDashboard;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Hr.Dashboards;

/// <summary>
/// Spec §174: the Compliance Dashboard must report real computed numbers, not zeros/placeholders, reusing
/// the same <c>DashboardMetrics</c> computations the Clinical Workforce Dashboard already established. Set
/// up here against a real (SQLite in-memory) ApplicationDbContext with one employee holding one verified,
/// soon-expiring license; one completed mandatory training; one titer-confirmed-immune vaccination dose;
/// and one contract expiring soon -- every figure should reflect that real data.
/// </summary>
public sealed class GetComplianceDashboardQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture;
    private readonly FakeDateTimeProvider _dateTimeProvider = new();

    public GetComplianceDashboardQueryHandlerTests()
    {
        _fixture = new SqliteInMemoryFixture();

        var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);

        var organization = Organization.Create("ORG1", "GreenLand Health");
        var facility = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var jobFamily = JobFamily.Create("JF1", "Nursing");
        var orgUnit = OrgUnit.Create(facility.Id, "OU1", "ICU", OrgUnitType.Department);
        var job = Job.Create("ICU-RN", "ICU Registered Nurse", jobFamily.Id);
        var position = Position.Create("POS1", job.Id, facility.Id, orgUnit.Id, PositionEmploymentType.FullTime);

        var employee = Employee.Create(
            "EMP1", PersonName.Create("Sara", "Youssef"), Gender.Female, new DateOnly(1990, 1, 1),
            today.AddYears(-2), EmployeeType.FullTime, position.Id, 1.0m);

        _fixture.DbContext.AddRange(organization, facility, jobFamily, orgUnit, job, position, employee);
        _fixture.DbContext.SaveChanges();

        // One verified professional license expiring in 30 days -- counts toward both Credential Compliance
        // (Verified) and License Expirations Next 90 Days.
        var credential = Credential.Create(
            employee.Id, CredentialCategory.ProfessionalLicense, "LIC-1", "Ministry of Health", "AE",
            today.AddYears(-1), today.AddDays(30), null, null);
        credential.SubmitForVerification();
        credential.MarkVerified("QA Officer", DateTimeOffset.UtcNow, "Primary source", "MOH registry", true);
        _fixture.DbContext.Credentials.Add(credential);

        // One mandatory course, completed today -- Training Compliance should be 100%.
        var course = TrainingCourse.Create(
            "INF-CTRL", "Infection Control", TrainingCategory.Mandatory, null, 4m,
            isMandatory: true, validityMonths: 12, positionId: null, jobId: null, orgUnitId: null, facilityId: null);
        _fixture.DbContext.TrainingCourses.Add(course);
        _fixture.DbContext.SaveChanges();

        var session = TrainingSession.Create(course.Id, TrainingDeliveryMode.Classroom, today.AddDays(-5), today.AddDays(-5), null, null, null, null);
        _fixture.DbContext.TrainingSessions.Add(session);
        _fixture.DbContext.SaveChanges();

        var enrollment = TrainingEnrollment.Create(session.Id, employee.Id, DateTimeOffset.UtcNow.AddDays(-10));
        enrollment.MarkCompleted(today.AddDays(-5), 95m, null);
        _fixture.DbContext.TrainingEnrollments.Add(enrollment);

        // One titer-confirmed-immune vaccination dose -- Vaccination Compliance should be 100%.
        var vaccination = VaccinationRecord.Create(employee.Id, "Hepatitis B", 1, today.AddYears(-1), "Occupational Health", null, null, null);
        vaccination.RecordTiterResult("Positive", ImmunityStatus.Immune);
        _fixture.DbContext.VaccinationRecords.Add(vaccination);

        // One active contract expiring in 45 days -- Contract Expirations Next 90 Days should be 1.
        var contract = EmploymentContract.Create(
            "C-0001", employee.Id, position.Id, ContractType.FixedTerm, today.AddYears(-1), today.AddDays(45),
            probationMonths: null, noticePeriodDays: 30, baseSalary: 5000m, allowancesTotal: null, workHoursPerWeek: 40, clauses: null);
        contract.Activate();
        _fixture.DbContext.EmploymentContracts.Add(contract);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ReturnsRealComputedNumbers_NotZerosOrPlaceholders()
    {
        var handler = new GetComplianceDashboardQueryHandler(_fixture.DbContext, _dateTimeProvider);

        var result = await handler.Handle(new GetComplianceDashboardQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var dto = result.Value;

        Assert.Equal(100m, dto.CredentialCompliancePercent);
        Assert.Equal(1, dto.LicenseExpirationsNext90Days);
        Assert.Equal(100m, dto.TrainingCompliancePercent);
        Assert.Equal(100m, dto.VaccinationCompliancePercent);
        Assert.Equal(1, dto.ContractExpirationsNext90Days);
    }

    [Fact]
    public async Task Handle_FacilityScoped_ExcludesEmployeesFromOtherFacilities()
    {
        var handler = new GetComplianceDashboardQueryHandler(_fixture.DbContext, _dateTimeProvider);
        var realFacilityId = _fixture.DbContext.Facilities.Single().Id;

        var scoped = await handler.Handle(new GetComplianceDashboardQuery(realFacilityId), CancellationToken.None);
        var unrelatedScoped = await handler.Handle(new GetComplianceDashboardQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(scoped.IsSuccess);
        Assert.Equal(100m, scoped.Value.CredentialCompliancePercent);

        Assert.True(unrelatedScoped.IsSuccess);
        Assert.Null(unrelatedScoped.Value.CredentialCompliancePercent);
        Assert.Equal(0, unrelatedScoped.Value.ContractExpirationsNext90Days);
    }

    public void Dispose() => _fixture.Dispose();
}
