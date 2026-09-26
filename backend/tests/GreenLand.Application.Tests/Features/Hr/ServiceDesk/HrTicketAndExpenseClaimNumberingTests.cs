using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Ess.Expenses;
using GreenLand.Application.Features.Hr.ServiceDesk.Commands.CreateHrTicket;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Hr.ServiceDesk;

/// <summary>
/// Two HR endpoints numbered their documents by counting rows (HIS-224).
///
/// <para>
/// <b>What was wrong, in the generator's own words.</b> <c>IDocumentNumberGenerator</c>'s summary names the
/// failure it was built to remove: <i>"read-then-write has a race window: two concurrent requests could both
/// read LastValue=5, both compute 6, and both hand out '…-000006'"</i>. These two endpoints did something
/// <b>strictly worse</b> — <c>CountAsync() + 1</c> — because a soft-deleted or filtered row changes the count
/// without changing the last number issued. That is why <c>IgnoreQueryFilters()</c> was there, and why it
/// still did not make the number right.
/// </para>
///
/// <para>
/// <b>The proportion is what made it worth fixing rather than tolerating:</b> across the whole backend the
/// <c>Count() + 1</c> shape appeared <b>exactly twice</b>, and the generator is already used at 52 call sites.
/// These were the two outliers, not a competing convention.
/// </para>
///
/// <para>
/// The tests assert <b>which counter was asked for</b>, not the string that came back — the format belongs to
/// the generator, which has its own tests, and asserting it here would pin the same thing twice and break both
/// when it legitimately changes.
/// </para>
/// </summary>
public class HrTicketAndExpenseClaimNumberingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeDateTimeProvider _clock = new();
    private readonly RecordingDocumentNumberGenerator _documentNumbers = new();

    private readonly Guid _employeeId;

    public HrTicketAndExpenseClaimNumberingTests()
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
    }

    // ---- the ticket endpoint -------------------------------------------------------------------------

    [Fact]
    public async Task CreatingATicket_AsksTheGeneratorForTheTckCounter()
    {
        var result = await new CreateHrTicketCommandHandler(_fixture.UnitOfWork, _clock, _documentNumbers)
            .Handle(
                new CreateHrTicketCommand(
                    _employeeId, TicketCategory.EmploymentCertificate, TicketPriority.Normal, "Letter", "Please"),
                CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        // The counter key, which is the contract between this handler and the generator.
        Assert.Equal("TCK", Assert.Single(_documentNumbers.Requested));

        // And the ticket carries what the generator returned -- not a number the handler computed itself.
        _fixture.DbContext.ChangeTracker.Clear();
        var ticket = await _fixture.DbContext.HrTickets.AsNoTracking().SingleAsync();

        Assert.Equal(_documentNumbers.Issued.Single(), ticket.TicketNumber);
    }

    [Fact]
    public async Task TwoTicketsInARow_TakeTwoDifferentNumbersFromTheGenerator()
    {
        // The defect made concrete: counting rows gives two concurrent callers the same N+1, and a
        // soft-deleted row makes the count disagree with the last number issued. The generator is asked twice
        // and answers differently, which is the property the count never had.
        for (var i = 0; i < 2; i++)
        {
            var result = await new CreateHrTicketCommandHandler(_fixture.UnitOfWork, _clock, _documentNumbers)
                .Handle(
                    new CreateHrTicketCommand(
                        _employeeId, TicketCategory.Complaint, TicketPriority.High, $"Subject {i}", "Detail"),
                    CancellationToken.None);

            Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        }

        Assert.Equal(["TCK", "TCK"], _documentNumbers.Requested);
        Assert.Equal(2, _documentNumbers.Issued.Distinct(StringComparer.Ordinal).Count());

        _fixture.DbContext.ChangeTracker.Clear();
        var numbers = await _fixture.DbContext.HrTickets.AsNoTracking().Select(t => t.TicketNumber).ToListAsync();

        Assert.Equal(2, numbers.Distinct(StringComparer.Ordinal).Count());
    }

    // ---- the ESS expense-claim endpoint -------------------------------------------------------------

    [Fact]
    public async Task CreatingAnEssExpenseClaim_AsksTheGeneratorForTheExpCounter()
    {
        var result = await new EssCreateMyExpenseClaimCommandHandler(
                new StubCurrentEmployeeResolver(_fixture.DbContext, _employeeId), _fixture.UnitOfWork,
                _fixture.DbContext, _documentNumbers)
            .Handle(new EssCreateMyExpenseClaimCommand("JOD", null), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        Assert.Equal("EXP", Assert.Single(_documentNumbers.Requested));

        _fixture.DbContext.ChangeTracker.Clear();
        var claim = await _fixture.DbContext.ExpenseClaims.AsNoTracking().SingleAsync();

        Assert.Equal(_documentNumbers.Issued.Single(), claim.ClaimNumber);
    }

    public void Dispose() => _fixture.Dispose();

    /// <summary>
    /// Records which counter each caller asked for and hands back a distinct number each time. A stub rather
    /// than the real generator because what is under test is <b>that the handler delegates</b> — the real one
    /// has its own tests for the number it produces, and using it here would assert the format twice.
    /// </summary>
    private sealed class RecordingDocumentNumberGenerator : IDocumentNumberGenerator
    {
        private int _next;

        public List<string> Requested { get; } = [];

        public List<string> Issued { get; } = [];

        public Task<string> GenerateAsync(string documentTypeKey, CancellationToken cancellationToken = default) =>
            GenerateAsync(documentTypeKey, facilityId: null, cancellationToken);

        public Task<string> GenerateAsync(
            string documentTypeKey, Guid? facilityId, CancellationToken cancellationToken = default)
        {
            Requested.Add(documentTypeKey);

            var issued = $"{documentTypeKey}-2026-{++_next:D6}";
            Issued.Add(issued);

            return Task.FromResult(issued);
        }
    }

    /// <summary>
    /// Returns the REAL seeded employee rather than a constructed one: the handler passes its id straight
    /// into a foreign key, and SQLite enforces that here, so a fabricated row would fail on the save rather
    /// than on the assertion.
    /// </summary>
    private sealed class StubCurrentEmployeeResolver(IApplicationDbContext dbContext, Guid employeeId)
        : ICurrentEmployeeResolver
    {
        public async Task<Result<Employee>> ResolveCurrentEmployeeAsync(CancellationToken cancellationToken)
        {
            var employee = await dbContext.Employees.FirstAsync(e => e.Id == employeeId, cancellationToken);

            return Result.Success(employee);
        }

        public Task<Result<ManagerTeamContext>> ResolveManagerTeamAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException("Not reached by the expense-claim path under test.");
    }
}
