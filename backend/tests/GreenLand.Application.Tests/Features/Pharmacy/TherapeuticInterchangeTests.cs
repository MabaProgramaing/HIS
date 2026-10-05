using GreenLand.Application.Features.Pharmacy.Substitution;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Therapeutic interchange protocols (spec §40; HIS-118).
///
/// <para>
/// Built <b>on</b> HIS-097's substitution rules, not beside them: the decision comes from
/// <c>SubstitutionGate</c> so "most specific wins" is resolved in exactly one place, and the
/// prescriber's agreement is HIS-097's <c>SubstitutionAcknowledgement</c> rather than a second
/// mechanism. What this task adds is the protocol — the conditions, the dose mapping, and the record
/// of ordered versus dispensed at concept level.
/// </para>
/// </summary>
public class TherapeuticInterchangeTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    private ApplyTherapeuticInterchangeCommandHandler Apply() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private SaveInterchangeProtocolCommandHandler SaveProtocol() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private EvaluateInterchangeQueryHandler Evaluate() => new(_fixture.DbContext, _clock);

    private InterchangeProtocolsQueryHandler Protocols() => new(_fixture.DbContext);

    private OrderInterchangesQueryHandler Applications() => new(_fixture.DbContext);

    // ---- The dose mapping ------------------------------------------------------------------------

    /// <summary>
    /// The point of the whole task. Pantoprazole 40 mg and omeprazole 20 mg are the same clinical
    /// decision and different numbers on the label, so an interchange without a dose mapping is an
    /// invitation to dispense the ordered number of the wrong molecule.
    /// </summary>
    [Fact]
    public async Task AnExplicitPair_MapsTheOrderedDoseToTheAlternativeDose()
    {
        var world = await BuildWorldAsync(orderedDose: 40m);

        await SaveProtocolAsync(world, mappings: [
            new InterchangeDoseMappingInput(40m, world.MilligramItemId, 20m, world.MilligramItemId, null),
            new InterchangeDoseMappingInput(20m, world.MilligramItemId, 10m, world.MilligramItemId, null),
        ]);

        var result = await Evaluate().Handle(
            new EvaluateInterchangeQuery(world.OrderId, world.AlternativeConceptId), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var evaluation = result.Value;
        Assert.True(evaluation.IsApprovedInterchange);
        Assert.Equal(40m, evaluation.OrderedDose);
        Assert.Equal(20m, evaluation.MappedDose);
        Assert.True(evaluation.MappedFromExplicitPair);
        Assert.NotNull(evaluation.InterchangeDoseMappingId);

        // Read with its unit, so a screen can say "40 mg → 20 mg" rather than "40 → 20".
        Assert.NotNull(evaluation.OrderedDoseUnitName);
        Assert.Equal(evaluation.OrderedDoseUnitName, evaluation.MappedDoseUnitName);
    }

    /// <summary>An explicit pair beats the linear factor, the same way a narrower rule beats a broader one.</summary>
    [Fact]
    public async Task AnExplicitPair_BeatsTheLinearFactor()
    {
        var world = await BuildWorldAsync(orderedDose: 40m);

        // The factor would give 40; the pair says 20.
        await SaveProtocolAsync(world, factor: 1m, mappings: [
            new InterchangeDoseMappingInput(40m, world.MilligramItemId, 20m, world.MilligramItemId, null),
        ]);

        var evaluation = (await Evaluate().Handle(
            new EvaluateInterchangeQuery(world.OrderId, world.AlternativeConceptId), CancellationToken.None)).Value;

        Assert.Equal(20m, evaluation.MappedDose);
        Assert.True(evaluation.MappedFromExplicitPair);
    }

    [Fact]
    public async Task WithNoPairForTheDose_TheLinearFactorIsUsed()
    {
        var world = await BuildWorldAsync(orderedDose: 80m);

        await SaveProtocolAsync(world, factor: 0.5m, mappings: [
            new InterchangeDoseMappingInput(40m, world.MilligramItemId, 20m, world.MilligramItemId, null),
        ]);

        var evaluation = (await Evaluate().Handle(
            new EvaluateInterchangeQuery(world.OrderId, world.AlternativeConceptId), CancellationToken.None)).Value;

        Assert.Equal(40m, evaluation.MappedDose);
        Assert.False(evaluation.MappedFromExplicitPair);
        Assert.Null(evaluation.InterchangeDoseMappingId);
    }

    /// <summary>
    /// No mapping and no factor is a visible gap, not a silent one-for-one. Dispensing the ordered
    /// number of a different molecule is exactly what this must not do by default.
    /// </summary>
    [Fact]
    public async Task WithNoMappingAtAll_NoDoseIsInvented()
    {
        var world = await BuildWorldAsync(orderedDose: 40m);

        var evaluation = (await Evaluate().Handle(
            new EvaluateInterchangeQuery(world.OrderId, world.AlternativeConceptId), CancellationToken.None)).Value;

        Assert.True(evaluation.IsApprovedInterchange);
        Assert.Equal(40m, evaluation.OrderedDose);
        Assert.Null(evaluation.MappedDose);
    }

    // ---- The conditions --------------------------------------------------------------------------

    /// <summary>An interchange outside its protocol is not refused, but it may not be silent either.</summary>
    [Fact]
    public async Task AnUnmetCondition_RequiresAReasonAndIsRecordedAsOutsideProtocol()
    {
        // The patient is 46; the protocol applies from 65.
        var world = await BuildWorldAsync(orderedDose: 40m, dateOfBirth: new DateOnly(1980, 1, 1));

        await SaveProtocolAsync(world, conditions: [
            new InterchangeConditionInput(InterchangeConditionType.MinimumAgeYears, 65, null),
        ]);

        var evaluation = (await Evaluate().Handle(
            new EvaluateInterchangeQuery(world.OrderId, world.AlternativeConceptId), CancellationToken.None)).Value;

        Assert.Single(evaluation.UnmetConditions);
        Assert.Contains("65 years", evaluation.UnmetConditions[0]);
        Assert.False(evaluation.CanApplyWithoutCeremony);

        // Without a reason: refused.
        var refused = await Apply().Handle(
            new ApplyTherapeuticInterchangeCommand(world.OrderId, world.AlternativeConceptId), CancellationToken.None);

        Assert.True(refused.IsFailure);
        Assert.Equal("Interchange.OutsideProtocol", refused.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        // With one: applied, and the record says so.
        var applied = await Apply().Handle(
            new ApplyTherapeuticInterchangeCommand(
                world.OrderId, world.AlternativeConceptId, null, "Consultant asked for it explicitly."),
            CancellationToken.None);

        Assert.True(applied.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var application = await _fixture.DbContext.InterchangeApplications.AsNoTracking().FirstAsync();
        Assert.True(application.WasOutsideProtocol);
        Assert.Equal("Consultant asked for it explicitly.", application.OutsideProtocolReason);
    }

    [Fact]
    public async Task AMetCondition_LetsTheInterchangeThroughWithoutCeremony()
    {
        var world = await BuildWorldAsync(orderedDose: 40m, dateOfBirth: new DateOnly(1950, 1, 1));

        await SaveProtocolAsync(world, conditions: [
            new InterchangeConditionInput(InterchangeConditionType.MinimumAgeYears, 65, null),
        ]);

        var evaluation = (await Evaluate().Handle(
            new EvaluateInterchangeQuery(world.OrderId, world.AlternativeConceptId), CancellationToken.None)).Value;

        Assert.Empty(evaluation.UnmetConditions);
        Assert.True(evaluation.CanApplyWithoutCeremony);
    }

    /// <summary>
    /// A protocol whose age limit passes because nobody recorded a date of birth is worse than no
    /// protocol: an unknown fact does not satisfy a condition.
    ///
    /// <para>
    /// Asserted on the entity rather than through the database, because that is where the rule lives
    /// and the current shapes cannot produce the case — a pharmacy order requires a patient and a
    /// patient requires a date of birth. The guarantee still matters: it is what a later caller with
    /// looser data will rely on.
    /// </para>
    /// </summary>
    [Fact]
    public void AConditionWhoseFactIsUnknown_IsNotSatisfied()
    {
        var alternativeId = Guid.NewGuid();

        var minimumAge = InterchangeCondition.Create(alternativeId, InterchangeConditionType.MinimumAgeYears, 65);
        var maximumAge = InterchangeCondition.Create(alternativeId, InterchangeConditionType.MaximumAgeYears, 12);
        var sameRoute = InterchangeCondition.Create(alternativeId, InterchangeConditionType.SameRouteOnly);

        Assert.False(minimumAge.IsSatisfiedBy(null, null));
        Assert.False(maximumAge.IsSatisfiedBy(null, null));
        Assert.False(sameRoute.IsSatisfiedBy(null, null));

        // And they do pass when the fact is known and favourable.
        Assert.True(minimumAge.IsSatisfiedBy(70, null));
        Assert.True(maximumAge.IsSatisfiedBy(8, null));
        Assert.True(sameRoute.IsSatisfiedBy(null, true));
    }

    // ---- The hospital's rule ---------------------------------------------------------------------

    /// <summary>
    /// The decision comes from HIS-097's resolver, so a rule forbidding interchange stops it here
    /// without this task re-deriving anything.
    /// </summary>
    [Fact]
    public async Task AForbiddingRule_StopsTheInterchange()
    {
        var world = await BuildWorldAsync(orderedDose: 40m);
        await AddRuleAsync(SubstitutionDecision.Forbidden);

        var applied = await Apply().Handle(
            new ApplyTherapeuticInterchangeCommand(world.OrderId, world.AlternativeConceptId), CancellationToken.None);

        Assert.True(applied.IsFailure);
        Assert.Equal("Interchange.Forbidden", applied.FirstError.Code);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty(await _fixture.DbContext.InterchangeApplications.AsNoTracking().ToListAsync());
    }

    /// <summary>
    /// A rule requiring the prescriber's agreement raises HIS-097's request rather than a second
    /// acknowledgement path, and the interchange waits.
    /// </summary>
    [Fact]
    public async Task ARuleRequiringAcknowledgement_RaisesTheRequestAndWaits()
    {
        var world = await BuildWorldAsync(orderedDose: 40m);
        await AddRuleAsync(SubstitutionDecision.RequiresAcknowledgement);

        var first = await Apply().Handle(
            new ApplyTherapeuticInterchangeCommand(world.OrderId, world.AlternativeConceptId), CancellationToken.None);

        Assert.True(first.IsFailure);
        Assert.Equal("Interchange.AwaitingPrescriber", first.FirstError.Code);
        Assert.Contains("has been raised", first.FirstError.Message);
        _fixture.DbContext.ChangeTracker.Clear();

        var request = await _fixture.DbContext.SubstitutionAcknowledgements.AsNoTracking().FirstAsync();
        Assert.Equal(SubstitutionAcknowledgementStatus.Pending, request.Status);
        Assert.Equal(MedicationAlternativeType.TherapeuticInterchange, request.AlternativeType);

        // Asking again does not raise a second request.
        var second = await Apply().Handle(
            new ApplyTherapeuticInterchangeCommand(world.OrderId, world.AlternativeConceptId), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Contains("waiting on the prescriber", second.FirstError.Message);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(1, await _fixture.DbContext.SubstitutionAcknowledgements.AsNoTracking().CountAsync());
    }

    /// <summary>Once the prescriber has agreed, the interchange applies and the record points at the answer.</summary>
    [Fact]
    public async Task OnceThePrescriberAgrees_TheInterchangeAppliesAndLinksTheAcknowledgement()
    {
        var world = await BuildWorldAsync(orderedDose: 40m);
        await AddRuleAsync(SubstitutionDecision.RequiresAcknowledgement);

        await Apply().Handle(
            new ApplyTherapeuticInterchangeCommand(world.OrderId, world.AlternativeConceptId), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var acknowledgement = await _fixture.DbContext.SubstitutionAcknowledgements.FirstAsync();
        acknowledgement.Decide(true, world.PrescriberId, _clock.UtcNow, "Agreed.");
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var applied = await Apply().Handle(
            new ApplyTherapeuticInterchangeCommand(world.OrderId, world.AlternativeConceptId), CancellationToken.None);

        Assert.True(applied.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var application = await _fixture.DbContext.InterchangeApplications.AsNoTracking().FirstAsync();
        Assert.Equal(acknowledgement.Id, application.SubstitutionAcknowledgementId);
        Assert.False(application.WasOutsideProtocol);
    }

    // ---- Ordered versus dispensed ----------------------------------------------------------------

    /// <summary>
    /// A dispense already records which product left the shelf. What it could not say is that the
    /// molecule changed, and that is not derivable from a product code.
    /// </summary>
    [Fact]
    public async Task TheRecord_KeepsOrderedAndDispensedAtConceptLevel()
    {
        var world = await BuildWorldAsync(orderedDose: 40m);

        await SaveProtocolAsync(world, mappings: [
            new InterchangeDoseMappingInput(40m, world.MilligramItemId, 20m, world.MilligramItemId, null),
        ]);

        var applied = await Apply().Handle(
            new ApplyTherapeuticInterchangeCommand(world.OrderId, world.AlternativeConceptId, world.ReasonItemId),
            CancellationToken.None);

        Assert.True(applied.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await Applications().Handle(new OrderInterchangesQuery(world.OrderId), CancellationToken.None);

        var record = Assert.Single(result.Value);
        Assert.Equal(world.OrderedConceptId, record.OrderedConceptId);
        Assert.Equal(world.AlternativeConceptId, record.DispensedConceptId);
        Assert.Equal("Pantoprazole 40 mg", record.OrderedConceptName);
        Assert.Equal("Omeprazole 20 mg", record.DispensedConceptName);
        Assert.Equal(40m, record.OrderedDose);
        Assert.Equal(20m, record.MappedDose);
        Assert.Equal(world.ReasonItemId, record.ReasonItemId);
        Assert.False(record.WasOutsideProtocol);
    }

    [Fact]
    public async Task AnUnapprovedSwap_IsNotAnInterchangeAtAll()
    {
        var world = await BuildWorldAsync(orderedDose: 40m, approveInterchange: false);

        var applied = await Apply().Handle(
            new ApplyTherapeuticInterchangeCommand(world.OrderId, world.AlternativeConceptId), CancellationToken.None);

        Assert.True(applied.IsFailure);
        Assert.Equal("Interchange.NotApproved", applied.FirstError.Code);
    }

    // ---- Governing it ----------------------------------------------------------------------------

    /// <summary>A protocol governs an interchange. A generic or brand swap is a different decision.</summary>
    [Fact]
    public async Task AGenericAlternative_CannotCarryAnInterchangeProtocol()
    {
        var world = await BuildWorldAsync(orderedDose: 40m, alternativeType: MedicationAlternativeType.Generic);

        var saved = await SaveProtocol().Handle(
            new SaveInterchangeProtocolCommand(world.MedicationAlternativeId, 1m), CancellationToken.None);

        Assert.True(saved.IsFailure);
        Assert.Equal("MedicationAlternative.NotAnInterchange", saved.FirstError.Code);
    }

    [Fact]
    public async Task TheProtocolQuery_ReturnsTheConditionsAndMappings()
    {
        var world = await BuildWorldAsync(orderedDose: 40m);

        await SaveProtocolAsync(
            world,
            factor: 0.5m,
            conditions: [new InterchangeConditionInput(InterchangeConditionType.MinimumAgeYears, 18, "Adults only.")],
            mappings: [new InterchangeDoseMappingInput(40m, world.MilligramItemId, 20m, world.MilligramItemId, null)]);

        var result = await Protocols().Handle(
            new InterchangeProtocolsQuery(world.OrderedConceptId), CancellationToken.None);

        var protocol = Assert.Single(result.Value);
        Assert.Equal(0.5m, protocol.DoseConversionFactor);
        Assert.Equal("Pantoprazole 40 mg", protocol.OrderedConceptName);
        Assert.Equal("Omeprazole 20 mg", protocol.AlternativeConceptName);

        var condition = Assert.Single(protocol.Conditions);
        Assert.Contains("18 years", condition.Description);

        var mapping = Assert.Single(protocol.DoseMappings);
        Assert.Equal(40m, mapping.OrderedDose);
        Assert.Equal(20m, mapping.AlternativeDose);
    }

    /// <summary>Saving again replaces the protocol wholesale rather than accumulating it.</summary>
    [Fact]
    public async Task SavingTheProtocolAgain_ReplacesItRatherThanAddingToIt()
    {
        var world = await BuildWorldAsync(orderedDose: 40m);

        await SaveProtocolAsync(world, mappings: [
            new InterchangeDoseMappingInput(40m, world.MilligramItemId, 20m, world.MilligramItemId, null),
            new InterchangeDoseMappingInput(20m, world.MilligramItemId, 10m, world.MilligramItemId, null),
        ]);

        await SaveProtocolAsync(world, mappings: [
            new InterchangeDoseMappingInput(40m, world.MilligramItemId, 30m, world.MilligramItemId, null),
        ]);

        var protocol = Assert.Single((await Protocols().Handle(
            new InterchangeProtocolsQuery(world.OrderedConceptId), CancellationToken.None)).Value);

        var mapping = Assert.Single(protocol.DoseMappings);
        Assert.Equal(30m, mapping.AlternativeDose);
    }

    // ---- Helpers ---------------------------------------------------------------------------------

    private async Task SaveProtocolAsync(
        World world,
        decimal? factor = null,
        IReadOnlyList<InterchangeConditionInput>? conditions = null,
        IReadOnlyList<InterchangeDoseMappingInput>? mappings = null)
    {
        var result = await SaveProtocol().Handle(
            new SaveInterchangeProtocolCommand(world.MedicationAlternativeId, factor, conditions, mappings),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task AddRuleAsync(SubstitutionDecision decision)
    {
        _fixture.DbContext.SubstitutionRules.Add(SubstitutionRule.Create(
            SubstitutionRuleScope.Enterprise,
            decision,
            new DateOnly(2026, 1, 1),
            alternativeType: MedicationAlternativeType.TherapeuticInterchange));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<World> BuildWorldAsync(
        decimal orderedDose,
        DateOnly? dateOfBirth = null,
        bool approveInterchange = true,
        MedicationAlternativeType alternativeType = MedicationAlternativeType.TherapeuticInterchange)
    {
        var db = _fixture.DbContext;
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        var prescriber = AppUser.Create(
            "prescriber", "hash", PersonName.Create("Dr", "Presc"), ContactInfo.Create("prescriber@example.test"));

        db.AppUsers.AddRange(pharmacist, prescriber);
        _currentUser.UserId = pharmacist.Id;

        var reasonCatalog = ClinicalCatalog.Create(
            "reason-medication-substitution", "Substitution Reasons", null, null, isSystem: true);
        db.ClinicalCatalogs.Add(reasonCatalog);
        await db.SaveChangesAsync();

        var reason = ClinicalCatalogItem.Create(reasonCatalog.Id, "FORMULARY", "Formulary interchange");
        db.ClinicalCatalogItems.Add(reason);

        var patient = Patient.Create(
            PersonName.Create("Test", "Patient"), dateOfBirth ?? new DateOnly(1980, 1, 1), BiologicalSex.Male);

        db.Patients.Add(patient);
        await db.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow.AddDays(-2), providerId: prescriber.Id);

        db.Encounters.Add(encounter);

        var ordered = MedicationConcept.Create("PANTO", "Pantoprazole 40 mg", catalogs.DoseFormId, catalogs.RouteId);
        var alternative = MedicationConcept.Create("OMEP", "Omeprazole 20 mg", catalogs.DoseFormId, catalogs.RouteId);

        db.MedicationConcepts.AddRange(ordered, alternative);

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Pantoprazole", "40 mg", MedicationRoute.Oral, "OD", new DateOnly(2026, 6, 1),
            prescriber.Id, MedicationSource.Inpatient);

        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id,
            patient.Id,
            encounter.Id,
            "Pantoprazole 40 mg",
            MedicationRoute.Oral,
            new DateOnly(2026, 6, 1),
            _clock.UtcNow.AddHours(-1),
            ordered.Id,
            doseDisplay: $"{orderedDose} mg",
            doseValue: orderedDose,
            doseUnitItemId: catalogs.DoseUnitId);

        db.PharmacyOrders.Add(order);

        Guid alternativeId = Guid.Empty;

        if (approveInterchange)
        {
            var relationship = MedicationAlternative.Create(
                ordered.Id, alternative.Id, alternativeType, rank: 1, requiresPrescriberApproval: false);

            db.MedicationAlternatives.Add(relationship);
            alternativeId = relationship.Id;
        }

        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        return new World(
            order.Id, ordered.Id, alternative.Id, alternativeId, catalogs.DoseUnitId, reason.Id, prescriber.Id);
    }

    private sealed record World(
        Guid OrderId,
        Guid OrderedConceptId,
        Guid AlternativeConceptId,
        Guid MedicationAlternativeId,
        Guid MilligramItemId,
        Guid ReasonItemId,
        Guid PrescriberId);

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
