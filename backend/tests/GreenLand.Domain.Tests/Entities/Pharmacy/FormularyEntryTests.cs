using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Domain.Tests.Entities.Pharmacy;

public class FormularyEntryTests
{
    private static FormularyEntry Create(
        FormularyStatus status = FormularyStatus.Formulary,
        DateOnly? effectiveFrom = null,
        bool requiresApproval = false) =>
        FormularyEntry.Create(
            Guid.NewGuid(), status, effectiveFrom ?? new DateOnly(2026, 1, 1), requiresApproval);

    [Fact]
    public void Create_StartsAtVersionOne()
    {
        var entry = Create();

        Assert.Equal(1, entry.Version);
        Assert.Null(entry.SupersedesEntryId);
    }

    [Fact]
    public void Create_WithInvertedWindow_Throws()
    {
        Assert.Throws<ArgumentException>(() => FormularyEntry.Create(
            Guid.NewGuid(), FormularyStatus.Formulary, new DateOnly(2026, 6, 1),
            effectiveTo: new DateOnly(2026, 5, 1)));
    }

    [Fact]
    public void SupersedeWith_ClosesThePreviousVersionTheDayBefore()
    {
        var original = Create(effectiveFrom: new DateOnly(2026, 1, 1));

        var next = original.SupersedeWith(FormularyStatus.Restricted, new DateOnly(2026, 7, 1), requiresApproval: true);

        Assert.Equal(new DateOnly(2026, 6, 30), original.EffectiveTo);
        Assert.Equal(2, next.Version);
        Assert.Equal(original.Id, next.SupersedesEntryId);
        Assert.Equal(original.MedicationConceptId, next.MedicationConceptId);
    }

    [Fact]
    public void SupersedeWith_DateNotAfterOriginal_Throws()
    {
        var original = Create(effectiveFrom: new DateOnly(2026, 6, 1));

        Assert.Throws<InvalidOperationException>(() => original.SupersedeWith(
            FormularyStatus.NonFormulary, new DateOnly(2026, 6, 1), requiresApproval: false));
    }

    [Fact]
    public void SupersedeWith_PreservesTheHistoricalStatus()
    {
        // The whole point of versioning: an order verified in March must still resolve to Formulary
        // even after the July decision moved the medication to Non-Formulary.
        var original = Create(FormularyStatus.Formulary, new DateOnly(2026, 1, 1));
        var next = original.SupersedeWith(FormularyStatus.NonFormulary, new DateOnly(2026, 7, 1), requiresApproval: false);

        Assert.True(original.IsInForceOn(new DateOnly(2026, 3, 15)));
        Assert.False(next.IsInForceOn(new DateOnly(2026, 3, 15)));
        Assert.Equal(FormularyStatus.Formulary, original.Status);
    }

    [Theory]
    [InlineData("2025-12-31", false)]
    [InlineData("2026-01-01", true)]
    [InlineData("2026-12-31", true)]
    public void IsInForceOn_OpenEndedEntry(string date, bool expected)
    {
        var entry = Create(effectiveFrom: new DateOnly(2026, 1, 1));

        Assert.Equal(expected, entry.IsInForceOn(DateOnly.Parse(date)));
    }

    [Fact]
    public void AllowsRoutineDispensing_OnlyWhenFormularyAndNoApprovalNeeded()
    {
        var onDate = new DateOnly(2026, 6, 1);

        Assert.True(Create(FormularyStatus.Formulary).AllowsRoutineDispensingOn(onDate));
        Assert.False(Create(FormularyStatus.Formulary, requiresApproval: true).AllowsRoutineDispensingOn(onDate));
        Assert.False(Create(FormularyStatus.Restricted).AllowsRoutineDispensingOn(onDate));
        Assert.False(Create(FormularyStatus.NonFormulary).AllowsRoutineDispensingOn(onDate));
    }
}

public class FormularyRestrictionTests
{
    [Fact]
    public void Create_SpecialtyRestrictionWithoutSpecialty_Throws()
    {
        // A restriction with no reference to evaluate would silently pass every check.
        Assert.Throws<ArgumentException>(() => FormularyRestriction.Create(
            Guid.NewGuid(), FormularyRestrictionType.Specialty));
    }

    [Fact]
    public void Create_IndicationRestrictionWithoutDiagnosis_Throws()
    {
        Assert.Throws<ArgumentException>(() => FormularyRestriction.Create(
            Guid.NewGuid(), FormularyRestrictionType.Indication));
    }

    [Fact]
    public void Create_AgeRestrictionWithoutBound_Throws()
    {
        Assert.Throws<ArgumentException>(() => FormularyRestriction.Create(
            Guid.NewGuid(), FormularyRestrictionType.AgeRange));
    }

    [Fact]
    public void Create_AgeRestrictionWithInvertedBounds_Throws()
    {
        Assert.Throws<ArgumentException>(() => FormularyRestriction.Create(
            Guid.NewGuid(), FormularyRestrictionType.AgeRange, minimumAgeYears: 18, maximumAgeYears: 12));
    }

    [Fact]
    public void Create_ApprovalRequiredNeedsNoReference()
    {
        var restriction = FormularyRestriction.Create(Guid.NewGuid(), FormularyRestrictionType.ApprovalRequired);

        Assert.True(restriction.IsActive);
    }

    [Fact]
    public void Create_NormalizesPrivilegeCode()
    {
        var restriction = FormularyRestriction.Create(
            Guid.NewGuid(), FormularyRestrictionType.PrescriberPrivilege, requiredPrivilegeCode: " onc-chemo ");

        Assert.Equal("ONC-CHEMO", restriction.RequiredPrivilegeCode);
    }
}

public class MedicationAlternativeTests
{
    [Fact]
    public void Create_SelfReference_Throws()
    {
        var id = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => MedicationAlternative.Create(
            id, id, MedicationAlternativeType.Generic));
    }

    [Fact]
    public void Create_TherapeuticInterchange_DefaultsToNeedingPrescriberApproval()
    {
        var alternative = MedicationAlternative.Create(
            Guid.NewGuid(), Guid.NewGuid(), MedicationAlternativeType.TherapeuticInterchange);

        Assert.True(alternative.RequiresPrescriberApproval);
    }

    [Fact]
    public void Create_GenericSwap_DoesNotDefaultToNeedingApproval()
    {
        var alternative = MedicationAlternative.Create(
            Guid.NewGuid(), Guid.NewGuid(), MedicationAlternativeType.Generic);

        Assert.False(alternative.RequiresPrescriberApproval);
    }

    [Fact]
    public void Create_ExplicitApprovalFlag_OverridesTheDefault()
    {
        var alternative = MedicationAlternative.Create(
            Guid.NewGuid(), Guid.NewGuid(), MedicationAlternativeType.TherapeuticInterchange,
            requiresPrescriberApproval: false);

        Assert.False(alternative.RequiresPrescriberApproval);
    }
}

public class MedicationProductTests
{
    private static MedicationProduct Create(decimal unitsPerPackage = 20m) =>
        MedicationProduct.Create(
            Guid.NewGuid(), "amox-a", "Amoxil", Guid.NewGuid(), unitsPerPackage);

    [Fact]
    public void Create_WithoutInventoryItem_Throws()
    {
        Assert.Throws<ArgumentException>(() => MedicationProduct.Create(
            Guid.NewGuid(), "AMOX-A", "Amoxil", Guid.Empty, 20m));
    }

    [Fact]
    public void Create_WithNonPositivePackSize_Throws()
    {
        Assert.Throws<ArgumentException>(() => Create(unitsPerPackage: 0m));
    }

    [Fact]
    public void Create_NormalizesCode_AndKeepsTheSubstitutionGroupReference()
    {
        var group = Guid.NewGuid();
        var product = MedicationProduct.Create(
            Guid.NewGuid(), "amox-a", "Amoxil", Guid.NewGuid(), 20m, substitutionGroupId: group);

        Assert.Equal("AMOX-A", product.Code);
        Assert.Equal(group, product.SubstitutionGroupId);
    }

    [Fact]
    public void SubstitutionGroup_IsReferenceData_NotACode()
    {
        // HIS-071: the group is a MedicationSubstitutionGroup row the product points at; the code
        // lives on the group, normalised once there.
        var group = MedicationSubstitutionGroup.Create(" amox-oral ", "Amoxicillin oral", "أموكسيسيلين فموي");

        Assert.Equal("AMOX-ORAL", group.Code);
        Assert.Equal("Amoxicillin oral", group.NameEn);
        Assert.True(group.IsActive);
        Assert.Throws<ArgumentException>(() => MedicationSubstitutionGroup.Create("X", " "));
    }

    [Fact]
    public void AdministrationUnit_ConvertsDosesExactly_AndNeedsItsFactor()
    {
        var tablet = Guid.NewGuid();
        var milligram = Guid.NewGuid();
        var product = MedicationProduct.Create(
            Guid.NewGuid(), "AMOX-A", "Amoxil", Guid.NewGuid(), 20m,
            dispensingUnitOfMeasureId: tablet,
            administrationUnitOfMeasureId: milligram, administrationUnitsPerDispensingUnit: 500m);

        Assert.Equal(10_000m, product.AdministrationUnitsFor(20m));
        Assert.Single(product.DeclaredConversions());
        Assert.Throws<ArgumentException>(() => MedicationProduct.Create(
            Guid.NewGuid(), "AMOX-B", "Amoxil", Guid.NewGuid(), 20m,
            dispensingUnitOfMeasureId: tablet, administrationUnitOfMeasureId: milligram));
    }

    [Fact]
    public void PackagesFor_ConvertsDispensingUnitsToPacks()
    {
        Assert.Equal(1.5m, Create(unitsPerPackage: 20m).PackagesFor(30m));
    }
}
