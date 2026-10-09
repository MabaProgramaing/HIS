using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class VitalSignsTests
{
    [Fact]
    public void Create_WithValidReading_RaisesDomainEvent()
    {
        var vitalSigns = VitalSigns.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            temperatureCelsius: 37.0m,
            heartRate: 72,
            painScore: 2);

        Assert.Equal(72, vitalSigns.HeartRate);
        Assert.Single(vitalSigns.DomainEvents);
    }

    [Fact]
    public void Create_WithoutEncounter_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            VitalSigns.Create(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void Create_WithPainScoreOutOfRange_Throws(int painScore)
    {
        Assert.Throws<ArgumentException>(() =>
            VitalSigns.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, painScore: painScore));
    }

    [Fact]
    public void CreateCorrection_IsANewReadingAtTheSameTime_LinkedToTheOriginal()
    {
        var takenAt = new DateTimeOffset(2026, 10, 8, 6, 0, 0, TimeSpan.Zero);
        var original = VitalSigns.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), takenAt, heartRate: 720);
        var corrector = Guid.NewGuid();

        var correction = original.CreateCorrection(
            corrector, null, null, null, 72, null, null, null, null, null, null, null, "Typo: 720", null, null);

        Assert.NotEqual(original.Id, correction.Id);
        Assert.Equal(original.Id, correction.CorrectsVitalSignsId);
        Assert.Equal(takenAt, correction.RecordedAt);
        Assert.Equal(original.EncounterId, correction.EncounterId);
        Assert.Equal(corrector, correction.RecordedBy);
        Assert.Equal(72, correction.HeartRate);
        Assert.Equal(720, original.HeartRate);
    }

    [Fact]
    public void MarkEnteredInError_KeepsTheValues_AndCannotBeRepeatedOrCorrected()
    {
        var reading = VitalSigns.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, heartRate: 72);

        reading.MarkEnteredInError(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), "Recorded on the wrong patient");

        Assert.NotNull(reading.EnteredInErrorAt);
        Assert.Equal("Recorded on the wrong patient", reading.EnteredInErrorReason);
        Assert.Equal(72, reading.HeartRate);
        Assert.Throws<InvalidOperationException>(() =>
            reading.MarkEnteredInError(Guid.NewGuid(), DateTimeOffset.UtcNow, Guid.NewGuid(), "again"));
        Assert.Throws<InvalidOperationException>(() =>
            reading.CreateCorrection(Guid.NewGuid(), null, null, null, 70, null, null, null, null, null, null, null, null, null, null));
    }

    [Fact]
    public void CreateCorrection_WithPainScoreOutOfRange_Throws()
    {
        var vitalSigns = VitalSigns.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() =>
            vitalSigns.CreateCorrection(Guid.NewGuid(), null, null, null, null, null, null, null, null, 15, null, null, null, null, null));
    }
}
