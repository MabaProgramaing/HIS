using GreenLand.Application.Features.Pharmacy.Formulary;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Pharmacy;

namespace GreenLand.Application.Tests.Features.Pharmacy;

public class RecordFormularyDecisionCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private RecordFormularyDecisionCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private static RecordFormularyDecisionCommand Command(
        Guid conceptId,
        FormularyStatus status = FormularyStatus.Formulary,
        DateOnly? effectiveFrom = null,
        bool requiresApproval = false,
        IReadOnlyList<FormularyRestrictionInput>? restrictions = null) =>
        new(conceptId, status, effectiveFrom ?? new DateOnly(2026, 1, 1), requiresApproval, null, null, null, restrictions);

    [Fact]
    public async Task Handle_FirstDecision_StartsAtVersionOne()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs);

        var result = await CreateHandler().Handle(Command(concept.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var entry = await _fixture.DbContext.FormularyEntries.FindAsync(result.Value);
        Assert.Equal(1, entry!.Version);
        Assert.Null(entry.SupersedesEntryId);
    }

    [Fact]
    public async Task Handle_SecondDecision_SupersedesRatherThanOverwrites()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs);

        var first = await CreateHandler().Handle(
            Command(concept.Id, FormularyStatus.Formulary, new DateOnly(2026, 1, 1)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await CreateHandler().Handle(
            Command(concept.Id, FormularyStatus.NonFormulary, new DateOnly(2026, 7, 1)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var original = await _fixture.DbContext.FormularyEntries.FindAsync(first.Value);
        var superseding = await _fixture.DbContext.FormularyEntries.FindAsync(second.Value);

        // The original decision keeps its status and simply stops being in force, so a verification
        // recorded in March is still explainable against Formulary.
        Assert.Equal(FormularyStatus.Formulary, original!.Status);
        Assert.Equal(new DateOnly(2026, 6, 30), original.EffectiveTo);
        Assert.True(original.IsInForceOn(new DateOnly(2026, 3, 15)));

        Assert.Equal(2, superseding!.Version);
        Assert.Equal(original.Id, superseding.SupersedesEntryId);
    }

    [Fact]
    public async Task Handle_SupersedingDecisionNotAfterTheCurrentOne_FailsConflict()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs);

        await CreateHandler().Handle(
            Command(concept.Id, effectiveFrom: new DateOnly(2026, 6, 1)), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            Command(concept.Id, FormularyStatus.Restricted, new DateOnly(2026, 6, 1)), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Formulary.InvalidSupersession", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_UnknownMedication_FailsValidation()
    {
        var result = await CreateHandler().Handle(Command(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Formulary.InvalidMedication", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_RestrictionMissingItsReference_FailsValidation()
    {
        // A specialty restriction with no specialty could never be evaluated, so it must not persist.
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs);

        var result = await CreateHandler().Handle(
            Command(concept.Id, restrictions: [new FormularyRestrictionInput(FormularyRestrictionType.Specialty)]),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Formulary.InvalidRestriction", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_ApprovalRequiredRestriction_IsStored()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs);

        var result = await CreateHandler().Handle(
            Command(
                concept.Id,
                FormularyStatus.Restricted,
                requiresApproval: true,
                restrictions: [new FormularyRestrictionInput(FormularyRestrictionType.ApprovalRequired, Notes: "Committee approval")]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var entry = await _fixture.DbContext.FormularyEntries.FindAsync(result.Value);
        await _fixture.DbContext.Entry(entry!).Collection(e => e.Restrictions).LoadAsync();

        Assert.True(entry!.RequiresApproval);
        Assert.Equal(FormularyRestrictionType.ApprovalRequired, Assert.Single(entry.Restrictions).RestrictionType);
    }

    public void Dispose() => _fixture.Dispose();
}

public class SaveMedicationAlternativeCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private SaveMedicationAlternativeCommandHandler CreateHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    [Fact]
    public async Task Handle_UnknownAlternative_FailsValidation()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs);

        var result = await CreateHandler().Handle(
            new SaveMedicationAlternativeCommand(
                null, concept.Id, Guid.NewGuid(), MedicationAlternativeType.Generic, 1, false, null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationAlternative.InvalidMedication", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_DuplicateRelationship_FailsConflict()
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);
        var concept = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs, "AMOX-500");
        var alternative = await PharmacyTestData.SeedConceptAsync(_fixture, catalogs, "AMPI-500");

        var command = new SaveMedicationAlternativeCommand(
            null, concept.Id, alternative.Id, MedicationAlternativeType.TherapeuticInterchange, 1, true, null);

        await CreateHandler().Handle(command, CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("MedicationAlternative.Duplicate", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public void Amend_RefusesAReferenceOrRationaleLongerThanTheRecordHolds()
    {
        var validator = new AmendFormularyEntryCommandValidator();

        Assert.True(validator.Validate(new AmendFormularyEntryCommand(Guid.NewGuid(), null, "P&T 2026/14", "Cheaper equivalent")).IsValid);
        Assert.False(validator.Validate(new AmendFormularyEntryCommand(Guid.NewGuid(), null, new string('x', 201), null)).IsValid);
        Assert.False(validator.Validate(new AmendFormularyEntryCommand(Guid.NewGuid(), null, null, new string('x', 4001))).IsValid);
    }
}
