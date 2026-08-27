using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class MedicationReconciliationTests
{
    [Fact]
    public void Create_RaisesDomainEvent()
    {
        var reconciliation = MedicationReconciliation.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), MedicationTransitionType.Admission,
            MedicationReconciliationClassification.Continue, Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(MedicationReconciliationClassification.Continue, reconciliation.Classification);
        Assert.Single(reconciliation.DomainEvents);
    }

    [Fact]
    public void Create_WithoutMedicationOrder_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            MedicationReconciliation.Create(
                Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, MedicationTransitionType.Admission,
                MedicationReconciliationClassification.Continue, Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Create_WithoutPerformer_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            MedicationReconciliation.Create(
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), MedicationTransitionType.Discharge,
                MedicationReconciliationClassification.Stop, Guid.Empty, DateTimeOffset.UtcNow));
    }
}
