using GreenLand.Application.Features.Emr.IntakeOutputRecords.Queries.GetIntakeOutputTotalsForPatient;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.IntakeOutputRecords;

public class GetIntakeOutputTotalsForPatientQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public GetIntakeOutputTotalsForPatientQueryHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var encounter = Encounter.Create(_patientId, EncounterType.Inpatient, "Admission", "Main Hospital", DateTimeOffset.UtcNow);
        _fixture.DbContext.Encounters.Add(encounter);

        var nurse = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(nurse);

        var inRangeStart = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero);

        // In range: intake 250 + 500 = 750, output 300
        _fixture.DbContext.IntakeOutputRecords.Add(
            IntakeOutputRecord.Create(_patientId, encounter.Id, IntakeOutputType.Intake, "Oral", 250m, nurse.Id, inRangeStart.AddHours(1)));
        _fixture.DbContext.IntakeOutputRecords.Add(
            IntakeOutputRecord.Create(_patientId, encounter.Id, IntakeOutputType.Intake, "IV", 500m, nurse.Id, inRangeStart.AddHours(2)));
        _fixture.DbContext.IntakeOutputRecords.Add(
            IntakeOutputRecord.Create(_patientId, encounter.Id, IntakeOutputType.Output, "Urine", 300m, nurse.Id, inRangeStart.AddHours(3)));

        // Out of range (the following day) -- must not be included in the totals
        _fixture.DbContext.IntakeOutputRecords.Add(
            IntakeOutputRecord.Create(_patientId, encounter.Id, IntakeOutputType.Intake, "Oral", 999m, nurse.Id, inRangeStart.AddDays(2)));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_SumsOnlyRecordsWithinRange()
    {
        var handler = new GetIntakeOutputTotalsForPatientQueryHandler(_fixture.DbContext);

        var from = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var to = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero);

        var result = await handler.Handle(new GetIntakeOutputTotalsForPatientQuery(_patientId, from, to), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(750m, result.Value.TotalIntakeMl);
        Assert.Equal(300m, result.Value.TotalOutputMl);
        Assert.Equal(450m, result.Value.NetBalanceMl);
    }

    public void Dispose() => _fixture.Dispose();
}
