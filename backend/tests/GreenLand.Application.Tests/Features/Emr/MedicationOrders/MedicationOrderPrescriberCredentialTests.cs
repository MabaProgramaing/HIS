using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Emr.MedicationOrders.Commands.PrescribeMedication;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.MedicationOrders;

/// <summary>
/// A suspended or unlicensed prescriber's medication order is refused at creation, the way an unlicensed
/// dispenser's is (HIS-154).
///
/// <para>
/// <b>What was missing.</b> Every credential check in the medication chain checked the person
/// <b>handling</b> the medicine and none checked the person who <b>ordered</b> it. Pharmacy consults HR's
/// credentialing data in three places before verifying and dispensing; <c>Features/Emr/MedicationOrders</c>
/// contained <b>zero</b> files mentioning a privilege, a credential or a licence. HIS-098 shipped as
/// <i>"a licence, not a job title, is what makes dispensing lawful"</i>, and the same is at least as true
/// of prescribing.
/// </para>
/// </summary>
public class MedicationOrderPrescriberCredentialTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly FakeCurrentEmployeeResolver _employees = new();
    private readonly FakePhysicianClinicalStatusProvider _credentials = new();

    private PrescribeMedicationCommandHandler Handler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _employees, _credentials);

    // ---- The gate refuses ---------------------------------------------------------------------------

    [Fact]
    public async Task APrescriberWhoseEmploymentHasEnded_IsRefused()
    {
        var world = await SeedAsync();
        _credentials.Status = Status(world.EmployeeId, employmentStatus: "Terminated", isActive: false);

        var result = await Handler().Handle(Command(world), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationOrder.PrescriberNotActive", result.FirstError.Code);
        Assert.Empty(await _fixture.DbContext.MedicationOrders.ToListAsync());
    }

    [Fact]
    public async Task APrescriberWhoseOnlyPrivilegeIsSuspended_IsRefused()
    {
        // The case the task is named for, and the shape that matters: the order must not exist.
        var world = await SeedAsync();
        _credentials.Status = Status(world.EmployeeId, privileges: [Privilege("Suspended")]);

        var result = await Handler().Handle(Command(world), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationOrder.PrescriberPrivilegesUnavailable", result.FirstError.Code);
        Assert.Empty(await _fixture.DbContext.MedicationOrders.ToListAsync());
    }

    [Theory]
    [InlineData("Revoked")]
    [InlineData("Expired")]
    public async Task ARevokedOrExpiredPrivilege_IsAlsoRefused(string status)
    {
        var world = await SeedAsync();
        _credentials.Status = Status(world.EmployeeId, privileges: [Privilege(status)]);

        var result = await Handler().Handle(Command(world), CancellationToken.None);

        Assert.Equal("MedicationOrder.PrescriberPrivilegesUnavailable", result.FirstError.Code);
    }

    [Fact]
    public async Task APrivilegeStatusThisCodeHasNeverHeardOf_IsRefusedRatherThanAccepted()
    {
        // THE test the pre-check asked for. The encounter gate blocks when every privilege is one of three
        // NAMED statuses, so a fourth string counts as a live privilege. PrivilegeGrantStatus happens to
        // have exactly four values today, so that list is exhaustive -- but the status crosses the
        // boundary as a STRING, and a fifth member added in HR would become a licence to prescribe with
        // nothing in EMR noticing. This gate asks the positive question, so an unknown status refuses.
        var world = await SeedAsync();
        _credentials.Status = Status(world.EmployeeId, privileges: [Privilege("UnderReview")]);

        var result = await Handler().Handle(Command(world), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationOrder.PrescriberPrivilegesUnavailable", result.FirstError.Code);
    }

    // ---- The gate lets legitimate prescribing through ----------------------------------------------

    [Fact]
    public async Task OneActivePrivilegeAmongSeveralClosedOnes_IsEnough()
    {
        var world = await SeedAsync();
        _credentials.Status = Status(
            world.EmployeeId,
            privileges: [Privilege("Expired"), Privilege("Revoked"), Privilege(nameof(PrivilegeGrantStatus.Active))]);

        var result = await Handler().Handle(Command(world), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
    }

    [Fact]
    public async Task AnEmployeeWithNoPrivilegesRecordedAtAll_IsNotBlockedByThePrivilegeRule()
    {
        // The encounter gate's Count > 0 guard, kept for its stated reason: an employee who legitimately
        // holds no clinical privileges in this system is not blocked by a privilege rule.
        var world = await SeedAsync();
        _credentials.Status = Status(world.EmployeeId, privileges: []);

        var result = await Handler().Handle(Command(world), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
    }

    // ---- The unavailable-status branch, decided rather than inherited by accident -------------------

    [Fact]
    public async Task ACallerWithNoLinkedEmployee_IsNotBlocked()
    {
        // FAIL-OPEN, inherited deliberately. The encounter gate's stated rationale is that a provider
        // reference is deliberately loose and the check "must preserve that looseness rather than invent
        // new FK enforcement". Failing closed here would fail on CONFIGURATION rather than on
        // credentials: a deployment whose HR privileges are not loaded would have every prescription
        // refused. See this task's LOG entry for the reasoning in full.
        var world = await SeedAsync(linkEmployee: false);

        var result = await Handler().Handle(Command(world), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
    }

    [Fact]
    public async Task AnEmployeeHrDoesNotTrackAsAClinician_IsNotBlocked()
    {
        // Same decision, one step further in: the caller IS an employee, but the provider has no clinical
        // status for them.
        var world = await SeedAsync();
        _credentials.Status = null;

        var result = await Handler().Handle(Command(world), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
    }

    // ---- The identity hop that would have made this gate inert -------------------------------------

    [Fact]
    public async Task TheGateLooksUpTheEmployeeId_NotTheAppUserId()
    {
        // The load-bearing test. PrescriberId is currentUser.UserId -- an AppUser id -- while
        // IPhysicianClinicalStatusProvider.GetAsync takes an EMPLOYEE id. Passing one as the other would
        // resolve nothing, fail open every time, and leave a gate that enforces nothing while every test
        // it has passes. That is HIS-144's mistake exactly, and it is invisible without this assertion.
        var world = await SeedAsync();
        _credentials.Status = Status(world.EmployeeId, privileges: [Privilege("Suspended")]);

        await Handler().Handle(Command(world), CancellationToken.None);

        var queried = Assert.Single(_credentials.Queried);
        Assert.Equal(world.EmployeeId, queried);
        Assert.NotEqual(_currentUser.UserId, queried);
    }

    // ---- Harness -----------------------------------------------------------------------------------

    private sealed record World(Guid PatientId, Guid EncounterId, Guid EmployeeId);

    private async Task<World> SeedAsync(bool linkEmployee = true)
    {
        var db = _fixture.DbContext;

        var patient = Patient.Create(
            PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        db.Patients.Add(patient);

        // PrescriberId is an FK to AppUsers, so a real row is required even on the paths where the gate
        // lets the order through -- SQLite DOES enforce foreign keys in this fixture.
        var prescriber = AppUser.Create(
            "dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        db.AppUsers.Add(prescriber);
        _currentUser.UserId = prescriber.Id;

        await db.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Review", "Main", DateTimeOffset.UtcNow);
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        // Not persisted: the gate reaches the employee through ICurrentEmployeeResolver, and the double
        // hands one back directly, which is also what lets the "no linked employee" branch be tested
        // without deleting rows. Construction copied from OpenEncounterCommandHandlerTests.
        var employee = linkEmployee
            ? Employee.Create(
                "EMP1", PersonName.Create("Dee", "Doc"), Gender.Female, new DateOnly(1980, 1, 1),
                new DateOnly(2020, 1, 1), EmployeeType.FullTime, Guid.NewGuid(), 1.0m)
            : null;

        _employees.Employee = employee;

        return new World(patient.Id, encounter.Id, employee?.Id ?? Guid.NewGuid());
    }

    private static PhysicianClinicalStatus Status(
        Guid employeeId,
        string employmentStatus = "Active",
        bool isActive = true,
        IReadOnlyList<PhysicianPrivilegeStatus>? privileges = null) =>
        new(employeeId, "Dr Test", employmentStatus, isActive, [], privileges ?? []);

    private static PhysicianPrivilegeStatus Privilege(string status) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Prescribing", null, status, new DateOnly(2026, 1, 1), null);

    private static PrescribeMedicationCommand Command(World world) =>
        new(world.PatientId, world.EncounterId, "Amoxicillin", "500mg", MedicationRoute.Oral,
            "Three times daily", new DateOnly(2026, 1, 1), MedicationSource.Outpatient,
            null, null, null, null, null, null, null, null);

    public void Dispose() => _fixture.Dispose();
}
