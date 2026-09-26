using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Domain.Tests.Entities.Pharmacy;

/// <summary>
/// The rules that make a compounded preparation trustworthy (spec §33, §34): a published recipe never
/// changes under a batch that was made from it, and nobody checks their own work.
/// </summary>
public class CompoundingFormulaVersionTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private static CompoundingFormulaVersion Draft(decimal expectedYield = 100m, decimal? tolerance = null) =>
        CompoundingFormulaVersion.CreateDraft(
            Guid.NewGuid(), 1, "Dissolve, mix, fill.", expectedYield, tolerance);

    [Fact]
    public void UpdateDraft_AfterPublishing_IsRefused()
    {
        var version = Draft();
        version.Publish(Guid.NewGuid(), Now, hasIngredients: true);

        var act = () => version.UpdateDraft("Rewritten.", 200m, null, null, null, null, null, null);

        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void Publish_WithoutIngredients_IsRefused()
    {
        var version = Draft();

        Assert.Throws<InvalidOperationException>(() => version.Publish(Guid.NewGuid(), Now, hasIngredients: false));
        Assert.Equal(FormulaVersionStatus.Draft, version.Status);
    }

    [Fact]
    public void Publish_MakesTheVersionProducible()
    {
        var version = Draft();
        var pharmacist = Guid.NewGuid();

        version.Publish(pharmacist, Now, hasIngredients: true);

        Assert.Equal(FormulaVersionStatus.Published, version.Status);
        Assert.True(version.IsProducible);
        Assert.Equal(pharmacist, version.PublishedByUserId);
        Assert.Equal(Now, version.PublishedAt);
    }

    [Fact]
    public void Retire_LeavesTheVersionResolvableButNotProducible()
    {
        var version = Draft();
        version.Publish(Guid.NewGuid(), Now, hasIngredients: true);

        version.Retire(Now.AddDays(30));

        Assert.Equal(FormulaVersionStatus.Retired, version.Status);
        Assert.False(version.IsProducible);
        Assert.Equal(Now.AddDays(30), version.RetiredAt);
    }

    [Fact]
    public void IsYieldWithinTolerance_WithNoToleranceSet_AcceptsAnyYield()
    {
        var version = Draft(expectedYield: 100m);

        Assert.True(version.IsYieldWithinTolerance(40m));
    }

    [Theory]
    [InlineData(95, true)]
    [InlineData(105, true)]
    [InlineData(94, false)]
    [InlineData(106, false)]
    public void IsYieldWithinTolerance_RespectsThePublishedPercentage(decimal actual, bool expected)
    {
        var version = Draft(expectedYield: 100m, tolerance: 5m);

        Assert.Equal(expected, version.IsYieldWithinTolerance(actual));
    }

    [Fact]
    public void QuantityFor_ScalesTheRecipeToTheBatchSize()
    {
        var ingredient = CompoundingFormulaIngredient.Create(Guid.NewGuid(), Guid.NewGuid(), 10m);

        Assert.Equal(5m, ingredient.QuantityFor(expectedYield: 100m, batchSize: 50m));
        Assert.Equal(20m, ingredient.QuantityFor(expectedYield: 100m, batchSize: 200m));
    }
}

public class CompoundedPreparationTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private static CompoundedPreparation Prepared(Guid preparer, decimal actualYield = 100m, int? beyondUseHours = null) =>
        CompoundedPreparation.Create(
            "BATCH-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            preparer, Now, actualYield, expectedYield: 100m, beyondUseHours: beyondUseHours);

    [Fact]
    public void Create_StartsAwaitingCheckAndRecordsTheYieldVariance()
    {
        var preparation = Prepared(Guid.NewGuid(), actualYield: 92m);

        Assert.Equal(PreparationStatus.AwaitingCheck, preparation.Status);
        Assert.Equal(-8m, preparation.YieldVariance);
        Assert.False(preparation.IsDispensableOn(Now));
    }

    [Fact]
    public void Create_WithABeyondUsePeriod_ComputesTheDateFromPreparationTime()
    {
        var preparation = Prepared(Guid.NewGuid(), beyondUseHours: 24);

        Assert.Equal(Now.AddHours(24), preparation.BeyondUseDate);
    }

    [Fact]
    public void Release_ByThePreparer_IsRefused()
    {
        var preparer = Guid.NewGuid();
        var preparation = Prepared(preparer);

        Assert.Throws<ArgumentException>(() => preparation.Release(preparer, Now));
        Assert.Equal(PreparationStatus.AwaitingCheck, preparation.Status);
    }

    [Fact]
    public void Release_ByASecondPharmacist_MakesItDispensable()
    {
        var preparation = Prepared(Guid.NewGuid());
        var checker = Guid.NewGuid();

        preparation.Release(checker, Now.AddMinutes(10));

        Assert.Equal(PreparationStatus.Released, preparation.Status);
        Assert.Equal(checker, preparation.CheckedByUserId);
        Assert.True(preparation.IsDispensableOn(Now.AddHours(1)));
    }

    [Fact]
    public void IsDispensableOn_AfterTheBeyondUseDate_IsFalse()
    {
        var preparation = Prepared(Guid.NewGuid(), beyondUseHours: 24);
        preparation.Release(Guid.NewGuid(), Now);

        Assert.True(preparation.IsDispensableOn(Now.AddHours(23)));
        Assert.False(preparation.IsDispensableOn(Now.AddHours(25)));
    }

    [Fact]
    public void Reject_RequiresACodedReasonAndKeepsTheRecord()
    {
        var preparation = Prepared(Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => preparation.Reject(Guid.NewGuid(), Now, Guid.Empty, null));

        preparation.Reject(Guid.NewGuid(), Now, Guid.NewGuid(), "Cloudy solution.");

        Assert.Equal(PreparationStatus.Rejected, preparation.Status);
        Assert.Equal("Cloudy solution.", preparation.RejectionNotes);
    }

    [Fact]
    public void Release_AfterRejection_IsRefused()
    {
        var preparation = Prepared(Guid.NewGuid());
        preparation.Reject(Guid.NewGuid(), Now, Guid.NewGuid(), null);

        Assert.Throws<InvalidOperationException>(() => preparation.Release(Guid.NewGuid(), Now));
    }

    [Fact]
    public void Destroy_BeforeRejectionOrQuarantine_IsRefused()
    {
        var preparation = Prepared(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(preparation.Destroy);

        preparation.Quarantine(Guid.NewGuid(), "Held pending sterility result.");
        preparation.Destroy();

        Assert.Equal(PreparationStatus.Destroyed, preparation.Status);
    }
}

public class CompoundingOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private static CompoundingOrder Order(Guid? patientId = null, Guid? pharmacyOrderId = null) =>
        CompoundingOrder.Create(
            "CMPD-1", Guid.NewGuid(), Guid.NewGuid(), 100m, Guid.NewGuid(), Now,
            patientId, pharmacyOrderId: pharmacyOrderId);

    [Fact]
    public void Create_AgainstAPharmacyOrderWithoutAPatient_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => Order(patientId: null, pharmacyOrderId: Guid.NewGuid()));
    }

    [Fact]
    public void Create_WithoutAPatient_IsAStockBatch()
    {
        var order = Order();

        Assert.False(order.IsPatientSpecific);
        Assert.Equal(CompoundingOrderStatus.Requested, order.Status);
    }

    [Fact]
    public void ReturnToQueue_AfterAFailedBatch_MakesTheOrderRequestedAgain()
    {
        var order = Order();
        order.MarkInPreparation();

        order.ReturnToQueue();

        Assert.Equal(CompoundingOrderStatus.Requested, order.Status);
    }

    [Fact]
    public void MarkCompleted_WithoutStartingPreparation_IsRefused()
    {
        var order = Order();

        Assert.Throws<InvalidOperationException>(order.MarkCompleted);
    }

    [Fact]
    public void Cancel_AfterCompletion_IsRefused()
    {
        var order = Order();
        order.MarkInPreparation();
        order.MarkCompleted();

        Assert.Throws<InvalidOperationException>(order.Cancel);
    }
}
