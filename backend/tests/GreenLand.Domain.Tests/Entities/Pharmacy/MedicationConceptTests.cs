using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Domain.Tests.Entities.Pharmacy;

public class MedicationConceptTests
{
    private static MedicationConcept Create(
        bool isControlled = false,
        Guid? controlledCategoryItemId = null,
        DateOnly? effectiveFrom = null,
        DateOnly? effectiveTo = null) =>
        MedicationConcept.Create(
            "amox-500", "Amoxicillin 500 mg", Guid.NewGuid(), Guid.NewGuid(),
            isControlled: isControlled, controlledCategoryItemId: controlledCategoryItemId,
            effectiveFrom: effectiveFrom, effectiveTo: effectiveTo);

    [Fact]
    public void Create_NormalizesCodeAndDefaultsToActive()
    {
        var concept = Create();

        Assert.Equal("AMOX-500", concept.Code);
        Assert.True(concept.IsActive);
    }

    [Fact]
    public void Create_WithoutDoseForm_Throws()
    {
        Assert.Throws<ArgumentException>(() => MedicationConcept.Create(
            "AMOX", "Amoxicillin", Guid.Empty, Guid.NewGuid()));
    }

    [Fact]
    public void Create_ControlledWithoutCategory_Throws()
    {
        // A controlled drug with no schedule cannot be routed by the register or the location gate.
        Assert.Throws<ArgumentException>(() => Create(isControlled: true));
    }

    [Fact]
    public void Create_NonControlled_DropsAnyControlledCategory()
    {
        var concept = MedicationConcept.Create(
            "PARA", "Paracetamol", Guid.NewGuid(), Guid.NewGuid(),
            isControlled: false, controlledCategoryItemId: Guid.NewGuid());

        Assert.Null(concept.ControlledCategoryItemId);
    }

    [Fact]
    public void Create_WithInvertedEffectiveWindow_Throws()
    {
        Assert.Throws<ArgumentException>(() => Create(
            effectiveFrom: new DateOnly(2026, 6, 1), effectiveTo: new DateOnly(2026, 5, 1)));
    }

    [Theory]
    [InlineData("2026-05-31", false)]
    [InlineData("2026-06-01", true)]
    [InlineData("2026-12-31", true)]
    [InlineData("2027-01-01", false)]
    public void IsSelectableOn_RespectsEffectiveWindow(string date, bool expected)
    {
        var concept = Create(effectiveFrom: new DateOnly(2026, 6, 1), effectiveTo: new DateOnly(2026, 12, 31));

        Assert.Equal(expected, concept.IsSelectableOn(DateOnly.Parse(date)));
    }

    [Fact]
    public void IsSelectableOn_InactiveConcept_IsNeverSelectable()
    {
        var concept = Create();
        concept.Deactivate();

        Assert.False(concept.IsSelectableOn(new DateOnly(2026, 6, 1)));
    }

}

public class MedicationConceptChildTests
{
    [Fact]
    public void Ingredient_WithStrengthButNoUnit_Throws()
    {
        // A bare number is not a strength; without its unit nothing downstream can compare doses.
        Assert.Throws<ArgumentException>(() => MedicationConceptIngredient.Create(
            Guid.NewGuid(), Guid.NewGuid(), 500m));
    }

    [Fact]
    public void Ingredient_WithNonPositiveStrength_Throws()
    {
        Assert.Throws<ArgumentException>(() => MedicationConceptIngredient.Create(
            Guid.NewGuid(), Guid.NewGuid(), 0m, Guid.NewGuid()));
    }

    [Fact]
    public void Ingredient_WithoutIngredientReference_Throws()
    {
        Assert.Throws<ArgumentException>(() => MedicationConceptIngredient.Create(Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void Route_WithoutRouteReference_Throws()
    {
        Assert.Throws<ArgumentException>(() => MedicationConceptRoute.Create(Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void Synonym_LowercasesLanguageCode()
    {
        var synonym = MedicationSynonym.Create(Guid.NewGuid(), " Amoxil ", "EN", isPreferred: true);

        Assert.Equal("en", synonym.LanguageCode);
        Assert.Equal("Amoxil", synonym.Term);
    }

    [Fact]
    public void Synonym_WithoutTerm_Throws()
    {
        Assert.Throws<ArgumentException>(() => MedicationSynonym.Create(Guid.NewGuid(), "  "));
    }
}
