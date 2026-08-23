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
    public void UpdateReading_UpdatesFields()
    {
        var vitalSigns = VitalSigns.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, heartRate: 72);

        vitalSigns.UpdateReading(
            temperatureCelsius: 38.5m,
            systolicBloodPressure: 130,
            diastolicBloodPressure: 85,
            heartRate: 95,
            respiratoryRate: 18,
            oxygenSaturation: 97m,
            weightKg: 70m,
            heightCm: 175m,
            painScore: 4,
            bloodGlucose: 100m,
            consciousnessScore: "Alert",
            notes: "Post-exercise");

        Assert.Equal(95, vitalSigns.HeartRate);
        Assert.Equal(38.5m, vitalSigns.TemperatureCelsius);
        Assert.Equal("Alert", vitalSigns.ConsciousnessScore);
        Assert.Equal("Post-exercise", vitalSigns.Notes);
    }

    [Fact]
    public void UpdateReading_WithPainScoreOutOfRange_Throws()
    {
        var vitalSigns = VitalSigns.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() =>
            vitalSigns.UpdateReading(null, null, null, null, null, null, null, null, 15, null, null, null));
    }
}
