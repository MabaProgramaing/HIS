using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence;
using GreenLand.Persistence.Interceptors;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

/// <summary>
/// Proves the "multiple clinicians editing" concurrency claim spec §111 asks for, end to end at
/// the EF layer: two independent DbContexts (standing in for two concurrent HTTP requests, each
/// with its own scoped context) load the same row, the first save wins, and the second -- still
/// holding the now-stale RowVersion it read before the first save committed -- must fail rather
/// than silently overwrite. See PHASE_21_END_TO_END_CLINICAL_TESTING_BLUEPRINT.md §2. This is the
/// scenario that motivated mapping DbUpdateConcurrencyException to 409 in GlobalExceptionHandler
/// (previously any real conflict surfaced as an unhelpful generic 500).
/// </summary>
public sealed class PatientConcurrencyTests : IDisposable
{
    private readonly SqliteConnection _connection;

    public PatientConcurrencyTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var setupContext = CreateContext();
        setupContext.Database.EnsureCreated();
    }

    private ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            // The production roster (HIS-228): a concurrency test that runs without the guards is not
            // reproducing the save path it claims to be testing.
            .AddInterceptors(InterceptorRoster.Production())
            .Options;

        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task TwoSessions_SecondSaveOnStaleRowVersion_ThrowsDbUpdateConcurrencyException()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);

        await using (var seedContext = CreateContext())
        {
            seedContext.Patients.Add(patient);
            await seedContext.SaveChangesAsync();
        }

        await using var sessionA = CreateContext();
        await using var sessionB = CreateContext();

        var patientA = await sessionA.Patients.FirstAsync(p => p.Id == patient.Id);
        var patientB = await sessionB.Patients.FirstAsync(p => p.Id == patient.Id);

        patientA.UpdateDemographics(
            PersonName.Create("Amina", "Haddad"), BiologicalSex.Female, null, BloodType.OPositive,
            null, null, "Updated by session A", "Amman", null);
        await sessionA.SaveChangesAsync();

        patientB.UpdateDemographics(
            PersonName.Create("Amina", "Haddad"), BiologicalSex.Female, null, BloodType.APositive,
            null, null, "Updated by session B", "Irbid", null);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => sessionB.SaveChangesAsync());
    }

    public void Dispose() => _connection.Dispose();
}
