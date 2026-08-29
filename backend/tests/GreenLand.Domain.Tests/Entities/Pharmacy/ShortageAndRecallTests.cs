using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Domain.Tests.Entities.Pharmacy;

/// <summary>
/// The rules that keep a shortage board and a recall chase honest (spec §39, §40): a resolved shortage
/// is history, and no follow-up closes on a claim with nothing behind it.
/// </summary>
public class MedicationShortageTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Start = new(2026, 6, 1);

    private static MedicationShortage Declare(Guid? locationId = null) =>
        MedicationShortage.Declare(
            Guid.NewGuid(), ShortageSeverity.Critical, Start, Guid.NewGuid(), Guid.NewGuid(), Now,
            pharmacyLocationId: locationId);

    [Fact]
    public void Declare_WithoutACodedReason_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => MedicationShortage.Declare(
            Guid.NewGuid(), ShortageSeverity.Limited, Start, Guid.Empty, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Declare_ExpectedToResolveBeforeItStarts_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => MedicationShortage.Declare(
            Guid.NewGuid(), ShortageSeverity.Limited, Start, Guid.NewGuid(), Guid.NewGuid(), Now,
            expectedResolutionDate: Start.AddDays(-1)));
    }

    [Fact]
    public void Resolve_EndsTheShortageAndMakesItReadOnly()
    {
        var shortage = Declare();

        shortage.Resolve(Guid.NewGuid(), Now, Start.AddDays(20));

        Assert.True(shortage.IsResolved);
        Assert.Throws<InvalidOperationException>(() =>
            shortage.Update(ShortageSeverity.Limited, Guid.NewGuid(), null, null, null));
    }

    [Fact]
    public void Resolve_BeforeItStarted_IsRefused()
    {
        var shortage = Declare();

        Assert.Throws<ArgumentException>(() => shortage.Resolve(Guid.NewGuid(), Now, Start.AddDays(-1)));
    }

    [Fact]
    public void AppliesOn_RespectsTheDateWindowAndTheLocationScope()
    {
        var locationId = Guid.NewGuid();
        var shortage = Declare(locationId);

        Assert.True(shortage.AppliesOn(Start.AddDays(3), locationId));
        Assert.False(shortage.AppliesOn(Start.AddDays(-1), locationId));
        Assert.False(shortage.AppliesOn(Start.AddDays(3), Guid.NewGuid()));

        shortage.Resolve(Guid.NewGuid(), Now, Start.AddDays(5));

        Assert.False(shortage.AppliesOn(Start.AddDays(6), locationId));
    }

    [Fact]
    public void AppliesOn_WithNoLocationScope_AppliesEverywhere()
    {
        var shortage = Declare();

        Assert.True(shortage.AppliesOn(Start, Guid.NewGuid()));
        Assert.True(shortage.AppliesOn(Start, null));
    }
}

public class RecallFollowUpTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private static RecallFollowUp FollowUp() =>
        RecallFollowUp.ForDispenseLine(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, Guid.NewGuid());

    [Fact]
    public void Create_StartsPendingAndOpen()
    {
        var followUp = FollowUp();

        Assert.Equal(RecallFollowUpStatus.Pending, followUp.Status);
        Assert.False(followUp.IsClosed);
    }

    [Fact]
    public void Record_CannotLeaveItPending()
    {
        var followUp = FollowUp();

        Assert.Throws<ArgumentException>(() =>
            followUp.Record(RecallFollowUpStatus.Pending, Guid.NewGuid(), Now, null, null, null));
    }

    [Fact]
    public void Record_ReturnedWithoutEvidence_IsRefused()
    {
        var followUp = FollowUp();

        Assert.Throws<ArgumentException>(() =>
            followUp.Record(RecallFollowUpStatus.Returned, Guid.NewGuid(), Now, null, null, null));

        followUp.Record(RecallFollowUpStatus.Returned, Guid.NewGuid(), Now, null, "PHRET-0001", null);

        Assert.True(followUp.IsClosed);
    }

    [Fact]
    public void Record_NotRetrievableWithoutAnExplanation_IsRefused()
    {
        var followUp = FollowUp();

        Assert.Throws<ArgumentException>(() =>
            followUp.Record(RecallFollowUpStatus.NotRetrievable, Guid.NewGuid(), Now, null, null, null));

        followUp.Record(RecallFollowUpStatus.NotRetrievable, Guid.NewGuid(), Now, null, null, "Dose already administered.");

        Assert.True(followUp.IsClosed);
    }

    [Fact]
    public void Record_PatientContactedWithoutAReference_IsRefused()
    {
        var followUp = FollowUp();

        Assert.Throws<ArgumentException>(() =>
            followUp.Record(RecallFollowUpStatus.PatientContacted, Guid.NewGuid(), Now, null, null, null));
    }

    [Fact]
    public void Record_AfterClosure_IsRefused()
    {
        var followUp = FollowUp();
        followUp.Record(RecallFollowUpStatus.Destroyed, Guid.NewGuid(), Now, null, "DEST-0001", null);

        Assert.Throws<InvalidOperationException>(() =>
            followUp.Record(RecallFollowUpStatus.Returned, Guid.NewGuid(), Now, null, "PHRET-0002", null));
    }

    [Fact]
    public void Acknowledged_IsProgressButNotClosure()
    {
        var followUp = FollowUp();
        followUp.Record(RecallFollowUpStatus.Acknowledged, Guid.NewGuid(), Now, null, null, null);

        Assert.False(followUp.IsClosed);

        followUp.Record(RecallFollowUpStatus.Returned, Guid.NewGuid(), Now, null, "PHRET-0003", null);

        Assert.True(followUp.IsClosed);
    }

    [Fact]
    public void ForPreparation_TracksACompoundedBatchInstead()
    {
        var preparationId = Guid.NewGuid();
        var followUp = RecallFollowUp.ForPreparation(Guid.NewGuid(), Guid.NewGuid(), preparationId, 1m, null);

        Assert.Equal(preparationId, followUp.CompoundedPreparationId);
        Assert.Null(followUp.DispenseLineId);
    }
}

public class DispenseLineSubstitutionTests
{
    [Fact]
    public void Create_ASubstitutionWithoutTypeOrReason_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => DispenseLine.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m,
            substitutedForMedicationConceptId: Guid.NewGuid()));
    }

    [Fact]
    public void Create_ASubstitutionForTheSameMedication_IsRefused()
    {
        var conceptId = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => DispenseLine.Create(
            Guid.NewGuid(), conceptId, Guid.NewGuid(), Guid.NewGuid(), 10m,
            substitutedForMedicationConceptId: conceptId,
            substitutionType: MedicationAlternativeType.Generic,
            substitutionReasonItemId: Guid.NewGuid()));
    }

    [Fact]
    public void Create_AGovernedSubstitution_KeepsBothMedications()
    {
        var ordered = Guid.NewGuid();
        var dispensed = Guid.NewGuid();

        var line = DispenseLine.Create(
            Guid.NewGuid(), dispensed, Guid.NewGuid(), Guid.NewGuid(), 10m,
            substitutedForMedicationConceptId: ordered,
            substitutionType: MedicationAlternativeType.ShortageSubstitute,
            substitutionReasonItemId: Guid.NewGuid());

        Assert.True(line.IsSubstitution);
        Assert.Equal(ordered, line.SubstitutedForMedicationConceptId);
        Assert.Equal(dispensed, line.MedicationConceptId);
    }

    [Fact]
    public void Create_AnOrdinaryLine_IsNotASubstitution()
    {
        var line = DispenseLine.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m);

        Assert.False(line.IsSubstitution);
    }
}
