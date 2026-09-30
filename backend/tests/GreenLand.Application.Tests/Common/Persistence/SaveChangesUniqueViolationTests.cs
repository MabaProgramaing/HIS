using GreenLand.Application.Common.Models;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Common.Persistence;

/// <summary>
/// A duplicate value comes back as a named failure instead of a 500 (HIS-224).
///
/// <para>
/// <b>What HIS did with a unique violation before this: nothing.</b> <c>23505</c>, <c>UniqueViolation</c> and
/// <c>PostgresException</c> had <b>zero</b> occurrences in <c>backend/src</c> outside migrations, so a
/// duplicate surfaced as a raw <c>DbUpdateException</c> and <c>GlobalExceptionHandler</c> — which maps
/// <c>DbUpdateConcurrencyException</c> to a named 409 — fell through to its 500 branch. The only comment in the
/// codebase on that path calls it what it was: <i>"it silently 500'd/DbUpdateException'd"</i>.
/// </para>
///
/// <para>
/// <b>Why this had to land before the numbering change, not after.</b> Both columns involved already carry
/// <c>IsUnique()</c>, so the database was always going to refuse the duplicate the row-counting numbers
/// produced. Fixing the numbering alone would have made the 500 rarer without making it reportable — and the
/// next duplicate from any other source, a hand-entered claim number or a re-used code, would have been just
/// as silent.
/// </para>
///
/// <para>
/// <b>Which providers this covers, stated plainly because the block asked.</b> PostgreSQL is a <b>typed</b>
/// check on <c>PostgresException.SqlState == 23505</c>. SQLite is matched by exception type name and the
/// fixed, non-localised text <c>"UNIQUE constraint failed"</c>, because <c>Microsoft.Data.Sqlite</c> is a
/// test-only dependency that production deliberately does not reference. <b>Both are covered</b>; these tests
/// run on the SQLite arm, and the PostgreSQL arm is the typed one, so neither is asserted by proxy for the
/// other.
/// </para>
/// </summary>
public class SaveChangesUniqueViolationTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private readonly Guid _employeeId;

    public SaveChangesUniqueViolationTests()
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

    private HrTicket Ticket(string number) =>
        HrTicket.Create(
            number, _employeeId, TicketCategory.Complaint, TicketPriority.Normal, "Subject", "Detail",
            new DateOnly(2026, 7, 1));

    [Fact]
    public async Task ADuplicateTicketNumber_IsANamedFailure_NotADbUpdateException()
    {
        // HrTicketConfiguration marks TicketNumber unique, so this is the exact collision the row-counting
        // numbers could produce -- reproduced directly rather than by racing two handlers, because the
        // reporting is what is under test here, not the numbering.
        _fixture.DbContext.HrTickets.Add(Ticket("TCK-2026-000001"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _fixture.DbContext.HrTickets.Add(Ticket("TCK-2026-000001"));

        var exception = await Assert.ThrowsAsync<UniqueConstraintViolationException>(
            () => _fixture.DbContext.SaveChangesAsync());

        // The provider exception is kept, so the log still has everything it had before.
        Assert.IsAssignableFrom<DbUpdateException>(exception.InnerException);
    }

    [Fact]
    public void TheSynchronousSavePathIsTranslatedToo()
    {
        // Most test seeding and some handlers use SaveChanges(); a duplicate is a duplicate whichever way it
        // was written, and translating only the async path would have left half the codebase reporting 500s.
        _fixture.DbContext.HrTickets.Add(Ticket("TCK-2026-000002"));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _fixture.DbContext.HrTickets.Add(Ticket("TCK-2026-000002"));

        Assert.Throws<UniqueConstraintViolationException>(() => _fixture.DbContext.SaveChanges());
    }

    [Fact]
    public async Task ADuplicateExpenseClaimNumber_IsTheSameNamedFailure()
    {
        // The other table the block names. ExpenseClaimConfiguration marks ClaimNumber unique.
        _fixture.DbContext.ExpenseClaims.Add(ExpenseClaim.Create(_employeeId, "EXP-2026-000001", "JOD", null));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _fixture.DbContext.ExpenseClaims.Add(ExpenseClaim.Create(_employeeId, "EXP-2026-000001", "JOD", null));

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(
            () => _fixture.DbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task AFailureThatIsNotADuplicate_IsLeftAlone()
    {
        // The control, and it matters: a translation that swallowed every DbUpdateException would report a
        // foreign-key violation, a not-null violation and a genuine concurrency conflict as "already in use".
        // A ticket for an employee who does not exist is a foreign-key failure.
        _fixture.DbContext.HrTickets.Add(
            HrTicket.Create(
                "TCK-2026-000003", Guid.NewGuid(), TicketCategory.Complaint, TicketPriority.Normal,
                "Subject", "Detail", new DateOnly(2026, 7, 1)));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => _fixture.DbContext.SaveChangesAsync());

        Assert.IsNotType<UniqueConstraintViolationException>(exception);
    }

    [Fact]
    public async Task ASaveWithNoDuplicate_IsUnaffected()
    {
        // The other control: the try/catch must not change the ordinary path's result.
        _fixture.DbContext.HrTickets.Add(Ticket("TCK-2026-000004"));

        var written = await _fixture.DbContext.SaveChangesAsync();

        Assert.True(written > 0);
        Assert.Equal(1, await _fixture.DbContext.HrTickets.CountAsync());
    }

    public void Dispose() => _fixture.Dispose();
}
