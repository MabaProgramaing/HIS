using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Tests.Features.Pharmacy;

public class SaveMedicationConceptCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private SaveMedicationConceptCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private static SaveMedicationConceptCommand Command(
        PharmacyTestData.Catalogs catalogs,
        Guid? id = null,
        string code = "AMOX-500",
        bool isControlled = false,
        Guid? controlledCategoryItemId = null,
        Guid? medicationDefinitionId = null,
        IReadOnlyList<MedicationIngredientInput>? ingredients = null,
        IReadOnlyList<Guid>? routeItemIds = null,
        IReadOnlyList<MedicationSynonymInput>? synonyms = null) =>
        new(
            id, code, "Amoxicillin 500 mg", null, "500 mg",
            catalogs.DoseFormId, catalogs.RouteId, null, null, null, null,
            isControlled, controlledCategoryItemId, false, null,
            AntimicrobialRestrictionLevel.Unrestricted, false, false, null,
            true, false, null, false, false, null, medicationDefinitionId, null, null, null, null,
            ingredients, routeItemIds, synonyms);

    [Fact]
    public async Task Handle_ValidCommand_CreatesConceptWithNormalizedCode()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var result = await CreateHandler().Handle(Command(catalogs, code: "amox-500"), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var concept = await _fixture.DbContext.MedicationConcepts.FindAsync(result.Value);
        Assert.NotNull(concept);
        Assert.Equal("AMOX-500", concept!.Code);
        Assert.True(concept.IsActive);
    }

    [Fact]
    public async Task Handle_DuplicateCode_FailsConflict()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        await CreateHandler().Handle(Command(catalogs), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(Command(catalogs), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationConcept.DuplicateCode", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_UnknownDoseForm_FailsValidation()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var command = Command(catalogs) with { DoseFormItemId = Guid.NewGuid() };

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationConcept.InvalidReference", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DeactivatedCatalogValue_FailsValidation()
    {
        // Inactive reference values stay resolvable for history but must not be selectable anew.
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var doseForm = await _fixture.DbContext.ClinicalCatalogItems.FindAsync(catalogs.DoseFormId);
        doseForm!.Deactivate();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(Command(catalogs), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationConcept.InvalidReference", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ControlledWithoutCategory_FailsValidation()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var result = await CreateHandler().Handle(Command(catalogs, isControlled: true), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationConcept.InvalidRequest", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DefaultRouteIsAlwaysStoredAsAPermittedRoute()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var result = await CreateHandler().Handle(Command(catalogs, routeItemIds: []), CancellationToken.None);

        var concept = await _fixture.DbContext.MedicationConcepts.FindAsync(result.Value);
        await _fixture.DbContext.Entry(concept!).Collection(c => c.Routes).LoadAsync();

        Assert.Equal(catalogs.RouteId, Assert.Single(concept!.Routes).RouteItemId);
    }

    [Fact]
    public async Task Handle_PrescribingLinkAlreadyUsed_FailsConflict()
    {
        // One EMR prescribing entry must resolve to exactly one pharmacy concept, otherwise an
        // incoming order would be ambiguous at intake.
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var definition = MedicationDefinition.Create("EMR-AMOX", "Amoxicillin");
        _fixture.DbContext.MedicationDefinitions.Add(definition);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await CreateHandler().Handle(
            Command(catalogs, code: "AMOX-A", medicationDefinitionId: definition.Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            Command(catalogs, code: "AMOX-B", medicationDefinitionId: definition.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationConcept.PrescribingLinkTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_Update_ReplacesIngredientsRatherThanAppending()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var created = await CreateHandler().Handle(
            Command(catalogs, ingredients: [new MedicationIngredientInput(catalogs.IngredientId, 500m, catalogs.DoseUnitId)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await CreateHandler().Handle(
            Command(catalogs, id: created.Value, ingredients: [new MedicationIngredientInput(catalogs.IngredientId, 250m, catalogs.DoseUnitId)]),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var concept = await _fixture.DbContext.MedicationConcepts.FindAsync(created.Value);
        await _fixture.DbContext.Entry(concept!).Collection(c => c.Ingredients).LoadAsync();

        Assert.Equal(250m, Assert.Single(concept!.Ingredients).StrengthValue);
    }

    public void Dispose() => _fixture.Dispose();
}

public class SetMedicationConceptActiveCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private SetMedicationConceptActiveCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_WithActiveProducts_RefusesDeactivation()
    {
        // Otherwise the product list keeps offering a medication the catalog says is withdrawn.
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs);
        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);

        _fixture.DbContext.MedicationProducts.Add(
            MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 20m));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new SetMedicationConceptActiveCommand(concept.Id, false), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationConcept.HasActiveProducts", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithoutActiveProducts_Deactivates()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs);

        var result = await CreateHandler().Handle(
            new SetMedicationConceptActiveCommand(concept.Id, false), CancellationToken.None);

        Assert.True(result.IsSuccess);

        _fixture.DbContext.ChangeTracker.Clear();
        var reloaded = await _fixture.DbContext.MedicationConcepts.FindAsync(concept.Id);
        Assert.False(reloaded!.IsActive);
    }

    public void Dispose() => _fixture.Dispose();
}

public class SaveMedicationProductCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private SaveMedicationProductCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private static SaveMedicationProductCommand Command(Guid conceptId, Guid itemId, Guid? id = null, string code = "AMOX-A", bool isPreferred = false) =>
        new(id, conceptId, code, "Amoxil", null, itemId, 20m, null, null, null, null, null, null, isPreferred, null, null, null);

    [Fact]
    public async Task Handle_SameInventoryItemTwice_FailsConflict()
    {
        // Two products on one stock item would make a dispense line's lot traceability ambiguous.
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs);
        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);

        await CreateHandler().Handle(Command(concept.Id, item.Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(Command(concept.Id, item.Id, code: "AMOX-B"), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationProduct.InventoryItemTaken", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_UnknownInventoryItem_FailsValidation()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs);

        var result = await CreateHandler().Handle(Command(concept.Id, Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationProduct.InvalidInventoryItem", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_MarkingPreferred_DemotesTheIncumbent()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs);
        var firstItem = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-1");
        var secondItem = await PharmacyTestData.SeedDrugItemAsync(_fixture, "DRUG-2");

        var first = await CreateHandler().Handle(
            Command(concept.Id, firstItem.Id, code: "AMOX-A", isPreferred: true), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await CreateHandler().Handle(
            Command(concept.Id, secondItem.Id, code: "AMOX-B", isPreferred: true), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var incumbent = await _fixture.DbContext.MedicationProducts.FindAsync(first.Value);
        Assert.False(incumbent!.IsPreferred);
    }

    /// <summary>
    /// A GTIN is refused on input when its GS1 check digit is wrong (HIS-058). Before this an invalid
    /// one was stored and the dispense label silently dropped AI (01) for it.
    /// </summary>
    [Theory]
    [InlineData("12345670", true)]          // GTIN-8, check digit 0
    [InlineData("012345678905", true)]      // GTIN-12 (UPC-A)
    [InlineData("4006381333931", true)]     // GTIN-13 (EAN-13)
    [InlineData("00012345678905", true)]    // GTIN-14
    [InlineData("12345678", false)]         // GTIN-8 with the wrong check digit
    [InlineData("4006381333932", false)]    // EAN-13 off by one
    [InlineData("1234567", false)]          // not a GS1 length
    [InlineData("123456789012345678", false)] // 18 digits is an SSCC, not a GTIN
    [InlineData("ABCDEFGH", false)]         // not digits
    public void Validator_AcceptsOnlyAGtinWithAValidCheckDigit(string gtin, bool expectedValid)
    {
        var command = Command(Guid.NewGuid(), Guid.NewGuid()) with { GlobalTradeItemNumber = gtin };

        var result = new SaveMedicationProductCommandValidator().Validate(command);

        Assert.Equal(expectedValid, result.IsValid);
        if (!expectedValid)
            Assert.Contains(result.Errors, e => e.PropertyName == nameof(SaveMedicationProductCommand.GlobalTradeItemNumber));
    }

    [Fact]
    public void Validator_LeavesAnEmptyGtinAlone()
    {
        Assert.True(new SaveMedicationProductCommandValidator().Validate(Command(Guid.NewGuid(), Guid.NewGuid())).IsValid);
        Assert.True(new SaveMedicationProductCommandValidator().Validate(
            Command(Guid.NewGuid(), Guid.NewGuid()) with { GlobalTradeItemNumber = "  " }).IsValid);
    }

    public void Dispose() => _fixture.Dispose();
}
