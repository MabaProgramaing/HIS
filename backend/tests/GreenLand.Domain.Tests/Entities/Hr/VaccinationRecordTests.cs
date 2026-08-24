using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class VaccinationRecordTests
{
    private static readonly DateOnly AdministeredDate = new(2026, 2, 1);

    [Fact]
    public void Create_WithDoseNumberBelowOne_Throws()
    {
        Assert.Throws<ArgumentException>(() => VaccinationRecord.Create(
            Guid.NewGuid(), "Hepatitis B", 0, AdministeredDate, "Clinic A", null, null, null));
    }

    [Fact]
    public void Create_WithBoosterDueBeforeAdministered_Throws()
    {
        Assert.Throws<ArgumentException>(() => VaccinationRecord.Create(
            Guid.NewGuid(), "Hepatitis B", 1, AdministeredDate, "Clinic A", null, AdministeredDate.AddDays(-1), null));
    }

    [Fact]
    public void Create_Valid_SetsFields()
    {
        var record = VaccinationRecord.Create(
            Guid.NewGuid(), "Influenza", 1, AdministeredDate, "Clinic A", "LOT123", AdministeredDate.AddYears(1), "Annual flu shot");

        Assert.Equal("Influenza", record.VaccineName);
        Assert.Equal(1, record.DoseNumber);
        Assert.Null(record.TiterResult);
    }

    [Fact]
    public void RecordTiterResult_Valid_SetsImmunityStatus()
    {
        var record = CreateValidRecord();

        record.RecordTiterResult("Positive", ImmunityStatus.Immune);

        Assert.Equal("Positive", record.TiterResult);
        Assert.Equal(ImmunityStatus.Immune, record.ImmunityStatus);
    }

    [Fact]
    public void RecordTiterResult_WhenAlreadyRecorded_Throws()
    {
        var record = CreateValidRecord();
        record.RecordTiterResult("Positive", ImmunityStatus.Immune);

        Assert.Throws<InvalidOperationException>(() => record.RecordTiterResult("Negative", ImmunityStatus.NotImmune));
    }

    private static VaccinationRecord CreateValidRecord() =>
        VaccinationRecord.Create(Guid.NewGuid(), "Hepatitis B", 1, AdministeredDate, "Clinic A", "LOT001", null, null);
}
