using GreenLand.Application.Features.Emr.Assessments.Commands.CorrectAssessment;
using GreenLand.Application.Features.Emr.ClinicalReference;
using GreenLand.Application.Features.Emr.Vitals;
using GreenLand.Application.Features.Emr.Vitals.Commands.CorrectVitalSigns;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;
using VitalSignsEntity = GreenLand.Domain.Entities.Emr.VitalSigns;

namespace GreenLand.Application.Tests.Features.Emr.Vitals;

/// <summary>
/// Recorded vital signs and assessments are never edited in place: a wrong one is marked entered in error
/// with a coded reason, and a correction is a new row that says what it replaces. Withdrawn rows stay in
/// the chart but stop counting.
/// </summary>
public class ObservationCorrectionTests : IDisposable
{
    private static readonly DateTimeOffset TakenAt = new(2026, 10, 8, 6, 0, 0, TimeSpan.Zero);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(TakenAt.AddMinutes(30));
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly Guid _patientId;
    private readonly Guid _readingId;
    private readonly Guid _assessmentId;
    private readonly Guid _wrongValueId;

    public ObservationCorrectionTests()
    {
        var db = _fixture.DbContext;
        ClinicalReferenceSeeder.SeedAsync(db).GetAwaiter().GetResult();

        var nurse = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        var visit = Encounter.Create(patient.Id, EncounterType.Inpatient, "Admission", "Main", TakenAt);
        db.AppUsers.Add(nurse);
        db.Patients.Add(patient);
        db.Encounters.Add(visit);
        db.SaveChanges();

        // 720 bpm: a typo for 72.
        var reading = VitalSignsEntity.Create(patient.Id, visit.Id, nurse.Id, TakenAt, heartRate: 720, weightKg: 70m);
        var assessment = Assessment.Create(patient.Id, "Fall risk", "High risk", nurse.Id, TakenAt, visit.Id, score: 45);
        db.VitalSigns.Add(reading);
        db.Assessments.Add(assessment);
        db.EarlyWarningBands.AddRange(
            EarlyWarningBand.Create(EarlyWarningParameter.HeartRate, null, 50m, null, 2, "Test standard"),
            EarlyWarningBand.Create(EarlyWarningParameter.HeartRate, 51m, 100m, null, 0, "Test standard"));
        db.SaveChanges();
        db.ChangeTracker.Clear();

        var catalogId = db.ClinicalCatalogs.Single(c => c.Code == EnteredInError.ReasonCatalog).Id;
        _wrongValueId = db.ClinicalCatalogItems.Single(i => i.CatalogId == catalogId && i.Code == "WRONG-VALUE").Id;

        _currentUser.UserId = nurse.Id;
        _patientId = patient.Id;
        _readingId = reading.Id;
        _assessmentId = assessment.Id;
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }

    private Task<GreenLand.Application.Common.Models.Result<Guid>> CorrectReading(Guid id, int heartRate) =>
        new CorrectVitalSignsCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock).Handle(
            new CorrectVitalSignsCommand(id, _wrongValueId, null, null, null, heartRate, null, null, 70m, null, null, null, null, "Re-measured"),
            CancellationToken.None);

    [Fact]
    public async Task CorrectingAReading_KeepsTheOriginal_WithdrawnWithItsReason_AndAddsTheReplacement()
    {
        var corrected = await CorrectReading(_readingId, 72);
        Assert.True(corrected.IsSuccess, corrected.IsFailure ? corrected.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var original = _fixture.DbContext.VitalSigns.Single(v => v.Id == _readingId);
        var replacement = _fixture.DbContext.VitalSigns.Single(v => v.Id == corrected.Value);

        Assert.Equal(720, original.HeartRate);
        Assert.NotNull(original.EnteredInErrorAt);
        Assert.Equal("Wrong value entered", original.EnteredInErrorReason);
        Assert.Equal(_readingId, replacement.CorrectsVitalSignsId);
        Assert.Equal(72, replacement.HeartRate);
        Assert.Equal(TakenAt, replacement.RecordedAt);
    }

    [Fact]
    public async Task AWithdrawnReading_NoLongerCounts_ForLatestValuesOrTheEarlyWarningTrend()
    {
        var corrected = await CorrectReading(_readingId, 72);
        _fixture.DbContext.ChangeTracker.Clear();

        // Ordered in memory by the handler, so it runs on the SQLite fixture.
        var trend = (await new GetPatientEarlyWarningTrendQueryHandler(_fixture.DbContext)
            .Handle(new GetPatientEarlyWarningTrendQuery(_patientId), CancellationToken.None)).Value;

        Assert.Equal(corrected.Value, Assert.Single(trend).VitalSignsId);
    }

    [Fact]
    public async Task AReadingIsWithdrawnOnce_AndOnlyTheCurrentOneCanBeCorrected()
    {
        await CorrectReading(_readingId, 72);
        _fixture.DbContext.ChangeTracker.Clear();

        var again = await CorrectReading(_readingId, 75);
        Assert.Equal("Observation.EnteredInError", again.FirstError.Code);

        var withdraw = await new MarkVitalSignsEnteredInErrorCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new MarkVitalSignsEnteredInErrorCommand(_readingId, _wrongValueId), CancellationToken.None);
        Assert.Equal("Observation.EnteredInError", withdraw.FirstError.Code);
    }

    [Fact]
    public async Task AWithdrawalNeedsAReasonFromTheCatalog()
    {
        var otherCatalogItem = _fixture.DbContext.ClinicalCatalogItems
            .First(i => i.CatalogId == _fixture.DbContext.ClinicalCatalogs.Single(c => c.Code == "reason-cancellation").Id).Id;

        var result = await new MarkVitalSignsEnteredInErrorCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new MarkVitalSignsEnteredInErrorCommand(_readingId, otherCatalogItem), CancellationToken.None);

        Assert.True(result.IsFailure);
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Null(_fixture.DbContext.VitalSigns.Single().EnteredInErrorAt);
    }

    [Fact]
    public async Task AnAssessment_IsCorrectedTheSameWay()
    {
        var corrected = await new CorrectAssessmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock).Handle(
            new CorrectAssessmentCommand(_assessmentId, _wrongValueId, 25, "Moderate risk", "Re-scored with the patient", null),
            CancellationToken.None);
        Assert.True(corrected.IsSuccess, corrected.IsFailure ? corrected.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var original = _fixture.DbContext.Assessments.Single(a => a.Id == _assessmentId);
        var replacement = _fixture.DbContext.Assessments.Single(a => a.Id == corrected.Value);
        Assert.Equal(45, original.Score);
        Assert.NotNull(original.EnteredInErrorAt);
        Assert.Equal(_assessmentId, replacement.CorrectsAssessmentId);
        Assert.Equal("Fall risk", replacement.AssessmentType);
        Assert.Equal(TakenAt, replacement.AssessedAt);

        var withdrawn = await new MarkAssessmentEnteredInErrorCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock)
            .Handle(new MarkAssessmentEnteredInErrorCommand(corrected.Value, _wrongValueId), CancellationToken.None);
        Assert.True(withdrawn.IsSuccess, withdrawn.IsFailure ? withdrawn.FirstError.Message : null);
    }
}
