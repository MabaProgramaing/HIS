using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class DiagnosisTests
{
    private static ClinicalCode Code => ClinicalCode.Create("ICD-11", "5A11", "Type 2 diabetes mellitus");

    [Fact]
    public void Create_SetsStatusActive()
    {
        var diagnosis = Diagnosis.Create(
            Guid.NewGuid(), Guid.NewGuid(), Code, "Type 2 diabetes", DiagnosisType.Confirmed, DateTimeOffset.UtcNow);

        Assert.Equal(DiagnosisStatus.Active, diagnosis.Status);
        Assert.Single(diagnosis.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyEncounterId_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Diagnosis.Create(Guid.NewGuid(), Guid.Empty, Code, "Text", DiagnosisType.Working, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ChangeStatus_UpdatesStatusAndRaisesEvent()
    {
        var diagnosis = Diagnosis.Create(
            Guid.NewGuid(), Guid.NewGuid(), Code, "Type 2 diabetes", DiagnosisType.Working, DateTimeOffset.UtcNow);
        diagnosis.ClearDomainEvents();

        diagnosis.ChangeStatus(DiagnosisStatus.RuledOut);

        Assert.Equal(DiagnosisStatus.RuledOut, diagnosis.Status);
        Assert.Single(diagnosis.DomainEvents);
    }
}
