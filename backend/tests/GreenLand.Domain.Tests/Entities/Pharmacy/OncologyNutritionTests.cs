using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Domain.Tests.Entities.Pharmacy;

/// <summary>
/// The rules that keep a hazardous or nutrition preparation honest (spec §35, §36): parameters that
/// carry their measurement time, a verification that does not survive the numbers it was given, and
/// configuration that has to actually configure something.
/// </summary>
public class PreparationClinicalContextTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    private static PreparationClinicalContext Context() => PreparationClinicalContext.Create(Guid.NewGuid());

    [Fact]
    public void RecordParameters_ABsaWithoutItsFormula_IsRefused()
    {
        var context = Context();

        Assert.Throws<ArgumentException>(() =>
            context.RecordParameters(170m, 70m, Now, null, 1.82m, null, null));
    }

    [Fact]
    public void RecordParameters_AfterVerification_ClearsIt()
    {
        var context = Context();
        context.RecordParameters(170m, 70m, Now, null, 1.82m, Guid.NewGuid(), null);
        context.Verify(Guid.NewGuid(), Now);

        context.RecordParameters(170m, 66m, Now.AddDays(1), null, 1.78m, Guid.NewGuid(), null);

        Assert.False(context.IsVerified);
        Assert.Null(context.VerifiedAt);
    }

    [Fact]
    public void Verify_WithNothingRecorded_IsRefused()
    {
        var context = Context();

        Assert.Throws<InvalidOperationException>(() => context.Verify(Guid.NewGuid(), Now));
    }

    [Fact]
    public void IsFreshAt_ComparesAgainstTheMeasurementTime()
    {
        var context = Context();
        context.RecordParameters(170m, 70m, Now, null, null, null, null);

        Assert.True(context.IsFreshAt(Now.AddHours(20), TimeSpan.FromHours(24)));
        Assert.False(context.IsFreshAt(Now.AddHours(30), TimeSpan.FromHours(24)));
    }

    [Fact]
    public void IsFreshAt_WithNoMeasurementTime_IsFalse()
    {
        var context = Context();
        context.RecordParameters(170m, 70m, null, null, null, null, null);

        Assert.False(context.IsFreshAt(Now, TimeSpan.FromDays(365)));
    }
}

public class PreparationSafetyCheckTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Answer_CannotLeaveTheItemPending()
    {
        var check = PreparationSafetyCheck.Create(Guid.NewGuid(), Guid.NewGuid(), isMandatory: true);

        Assert.Throws<ArgumentException>(() => check.Answer(SafetyCheckStatus.Pending, Guid.NewGuid(), Now, null));
    }

    [Fact]
    public void Answer_NotApplicableOnAMandatoryItem_NeedsAReason()
    {
        var check = PreparationSafetyCheck.Create(Guid.NewGuid(), Guid.NewGuid(), isMandatory: true);

        Assert.Throws<ArgumentException>(() => check.Answer(SafetyCheckStatus.NotApplicable, Guid.NewGuid(), Now, null));

        check.Answer(SafetyCheckStatus.NotApplicable, Guid.NewGuid(), Now, "No closed-system device for this drug.");

        Assert.Equal(SafetyCheckStatus.NotApplicable, check.Status);
        Assert.True(check.IsAnswered);
    }

    [Fact]
    public void Answer_NotApplicableOnAnOptionalItem_NeedsNoReason()
    {
        var check = PreparationSafetyCheck.Create(Guid.NewGuid(), Guid.NewGuid(), isMandatory: false);

        check.Answer(SafetyCheckStatus.NotApplicable, Guid.NewGuid(), Now, null);

        Assert.True(check.IsAnswered);
    }
}

public class NutritionComponentProfileTests
{
    [Fact]
    public void Create_WithNoFactorAtAll_IsRefused()
    {
        Assert.Throws<ArgumentException>(() =>
            NutritionComponentProfile.Create(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void Create_WithoutAUnit_IsRefused()
    {
        Assert.Throws<ArgumentException>(() =>
            NutritionComponentProfile.Create(Guid.NewGuid(), Guid.Empty, kilocaloriesPerUnit: 4m));
    }

    [Fact]
    public void Update_WithANegativeFactor_IsRefused()
    {
        var profile = NutritionComponentProfile.Create(Guid.NewGuid(), Guid.NewGuid(), kilocaloriesPerUnit: 4m);

        Assert.Throws<ArgumentException>(() => profile.Update(-1m, null, null, null));
    }

    [Fact]
    public void Create_StartsActive()
    {
        var profile = NutritionComponentProfile.Create(Guid.NewGuid(), Guid.NewGuid(), milliosmolesPerUnit: 5.5m);

        Assert.True(profile.IsActive);

        profile.Deactivate();

        Assert.False(profile.IsActive);
    }
}

public class NutritionOrderComponentTests
{
    [Fact]
    public void Create_WithoutAUnit_IsRefused()
    {
        Assert.Throws<ArgumentException>(() =>
            NutritionOrderComponent.Create(Guid.NewGuid(), Guid.NewGuid(), 100m, Guid.Empty));
    }

    [Fact]
    public void Create_WithANonPositiveAmount_IsRefused()
    {
        Assert.Throws<ArgumentException>(() =>
            NutritionOrderComponent.Create(Guid.NewGuid(), Guid.NewGuid(), 0m, Guid.NewGuid()));
    }
}

public class PreparationVerificationCheckTests
{
    [Fact]
    public void All_CoversEveryDimensionTheRequirementNames()
    {
        Assert.Equal(6, PreparationCheckDimensions.All.Count);
        Assert.Contains(PreparationCheckDimension.CalculatedVolume, PreparationCheckDimensions.All);
    }

    [Fact]
    public void Create_WithoutACheckingPharmacist_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => PreparationVerificationCheck.Create(
            Guid.NewGuid(), PreparationCheckDimension.Dose, Guid.Empty, DateTimeOffset.UtcNow));
    }
}
