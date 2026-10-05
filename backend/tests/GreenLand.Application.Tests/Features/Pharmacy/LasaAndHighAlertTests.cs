using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.HighAlert;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// High-alert and look-alike governance (spec §21; HIS-086): a configurable control per class of
/// risky medicine, tall-man spellings that only reach a screen once somebody approved them, a
/// confirmation step when two confusable medicines are in play, and an override that is recorded
/// rather than silent.
/// </summary>
public class LasaAndHighAlertTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private LotSelectionService LotSelection() =>
        new(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext),
            new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock);

    private HighAlertPolicyResolver Policies() => new(_fixture.DbContext);

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.DocumentNumberGenerator, _currentUser, _clock, new PharmacyUnitConversionService(_fixture.DbContext),
            LotSelection(), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.RefillGate(_fixture, _clock),
            Policies(), _fixture.ConcurrencyLock);

    private VerifyPharmacyOrderCommandHandler VerifyHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()),
            PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture));

    private SaveLasaGroupCommandHandler SaveGroupHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private ApproveLasaGroupCommandHandler ApproveGroupHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private LasaGroupsQueryHandler GroupsHandler() => new(_fixture.DbContext);

    private LasaAdvisoriesQueryHandler AdvisoriesHandler() => new(new LasaAdvisoryReader(_fixture.DbContext), _clock);

    private SaveHighAlertPolicyCommandHandler SavePolicyHandler() => new(_fixture.UnitOfWork, _fixture.DbContext);

    private GetHighAlertPoliciesQueryHandler PoliciesHandler() => new(Policies());

    private HighAlertOverrideReportQueryHandler ReportHandler() => new(_fixture.DbContext);

    // ---- The rules on their own ------------------------------------------------------------------

    [Fact]
    public void TheRules_TreatEachClassSeparately_AndTheBuiltInReproducesWhatCameBefore()
    {
        // A medicine can be more than one thing at once, and each is governed on its own.
        Assert.Equal(
            [HighAlertMedicationClass.HighAlert, HighAlertMedicationClass.Controlled],
            HighAlertRules.ClassesOf(isHighAlert: true, isControlled: true, isHazardous: false, isLookAlike: false));

        Assert.Empty(HighAlertRules.ClassesOf(false, false, false, false));

        // The built-in default is the rule that was hard-coded before HIS-086, so a facility that
        // configures nothing sees no change.
        Assert.Equal(HighAlertControl.IndependentDoubleCheck, HighAlertPolicy.BuiltInControl(HighAlertMedicationClass.HighAlert));
        Assert.Equal(HighAlertControl.IndependentDoubleCheck, HighAlertPolicy.BuiltInControl(HighAlertMedicationClass.Controlled));
        Assert.Equal(HighAlertControl.IndependentDoubleCheck, HighAlertPolicy.BuiltInControl(HighAlertMedicationClass.Hazardous));
        Assert.Equal(HighAlertControl.None, HighAlertPolicy.BuiltInControl(HighAlertMedicationClass.LookAlikeSoundAlike));

        Assert.True(HighAlertRules.IsSatisfied(HighAlertControl.None, false, false, false, false));
        Assert.True(HighAlertRules.IsSatisfied(HighAlertControl.IndependentDoubleCheck, true, false, false, false));
        Assert.False(HighAlertRules.IsSatisfied(HighAlertControl.BarcodeConfirmation, true, false, false, false));
        Assert.True(HighAlertRules.IsSatisfied(HighAlertControl.BarcodeConfirmation, false, true, false, false));
        Assert.True(HighAlertRules.IsSatisfied(HighAlertControl.WorkflowApproval, false, false, true, false));
        Assert.True(HighAlertRules.IsSatisfied(HighAlertControl.ExplicitConfirmation, false, false, false, true));
    }

    [Fact]
    public void AnExplicitConfirmation_IsTheLookAlikeControlAndNothingElses()
    {
        var policy = HighAlertPolicy.Create(
            null, HighAlertMedicationClass.Controlled, HighAlertControl.IndependentDoubleCheck, allowOverride: false);

        // Asking for a tick box where a second signature belongs is refused by the entity.
        Assert.Throws<ArgumentException>(() => policy.Update(HighAlertControl.ExplicitConfirmation, false));
    }

    [Fact]
    public void TallMan_ReachesAScreenOnlyOnceTheGroupIsApproved()
    {
        Assert.Equal("vinCRIStine", TallManRendering.DisplayNameFor("Vincristine", "vinCRIStine", groupIsApproved: true));
        Assert.Equal("Vincristine", TallManRendering.DisplayNameFor("Vincristine", "vinCRIStine", groupIsApproved: false));
        Assert.Equal("Vincristine", TallManRendering.DisplayNameFor("Vincristine", null, groupIsApproved: true));
    }

    // ---- Governance ---------------------------------------------------------------------------------

    [Fact]
    public async Task ALookAlikeGroup_NeedsTwoMedicines_AndRendersTallManOnlyOnceApproved()
    {
        var world = await BuildWorldAsync();

        var oneMember = new SaveLasaGroupCommandValidator().Validate(
            new SaveLasaGroupCommand("VINCA", "Vinca alkaloids", new DateOnly(2026, 1, 1),
                [new LasaGroupMemberInput(world.ConceptId, "vinCRIStine")]));

        Assert.False(oneMember.IsValid);

        var saved = await SaveGroupHandler().Handle(
            new SaveLasaGroupCommand(
                "VINCA", "Vinca alkaloids", new DateOnly(2026, 1, 1),
                [
                    new LasaGroupMemberInput(world.ConceptId, "vinCRIStine", 1),
                    new LasaGroupMemberInput(world.LookAlikeConceptId, "vinBLAStine", 2),
                ]),
            CancellationToken.None);

        Assert.True(saved.IsSuccess, saved.IsFailure ? saved.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        // Unapproved: the plain name is what a screen prints.
        var drafted = Assert.Single((await GroupsHandler().Handle(new LasaGroupsQuery(), CancellationToken.None)).Value);
        Assert.False(drafted.IsApproved);
        Assert.Equal("Vincristine", drafted.Members.Single(m => m.MedicationConceptId == world.ConceptId).DisplayName);

        var approved = await ApproveGroupHandler().Handle(new ApproveLasaGroupCommand(saved.Value), CancellationToken.None);
        Assert.True(approved.IsSuccess, approved.IsFailure ? approved.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var live = Assert.Single((await GroupsHandler().Handle(new LasaGroupsQuery(), CancellationToken.None)).Value);
        Assert.True(live.IsApproved);
        Assert.Equal("vinCRIStine", live.Members.Single(m => m.MedicationConceptId == world.ConceptId).DisplayName);
        Assert.Equal("vinBLAStine", live.Members.Single(m => m.MedicationConceptId == world.LookAlikeConceptId).DisplayName);
    }

    [Fact]
    public async Task RevisingAnApprovedGroup_ReturnsItToDraft_SoANewSpellingNeverRidesAnOldSignature()
    {
        var world = await BuildWorldAsync();
        await ApprovedGroupAsync(world);
        var group = Assert.Single((await GroupsHandler().Handle(new LasaGroupsQuery(), CancellationToken.None)).Value);
        Assert.True(group.IsApproved);

        var revised = await SaveGroupHandler().Handle(
            new SaveLasaGroupCommand(
                group.Code, "Vinca alkaloids (revised)", new DateOnly(2026, 2, 1),
                [
                    new LasaGroupMemberInput(world.LookAlikeConceptId, "VINblastine", 1),
                    new LasaGroupMemberInput(world.ConceptId, "vinCRIStine", 2),
                ],
                Id: group.Id, Notes: "Committee minute 14"),
            CancellationToken.None);

        Assert.True(revised.IsSuccess, revised.IsFailure ? revised.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var draft = Assert.Single((await GroupsHandler().Handle(new LasaGroupsQuery(), CancellationToken.None)).Value);
        Assert.False(draft.IsApproved);
        Assert.Null(draft.ApprovedOn);
        Assert.Equal("Vinca alkaloids (revised)", draft.NameEn);
        Assert.Equal(new DateOnly(2026, 2, 1), draft.EffectiveFrom);
        Assert.Equal("Committee minute 14", draft.Notes);

        // The new spelling is stored, but the screen prints the plain name until it is signed again.
        var lookAlike = draft.Members.Single(m => m.MedicationConceptId == world.LookAlikeConceptId);
        Assert.Equal("VINblastine", lookAlike.TallManName);
        Assert.NotEqual("VINblastine", lookAlike.DisplayName);
        Assert.Equal(1, lookAlike.DisplayOrder);
        Assert.Empty((await GroupsHandler().Handle(new LasaGroupsQuery(ApprovedOnly: true), CancellationToken.None)).Value);

        // The code is the group's identity.
        var renamed = await SaveGroupHandler().Handle(
            new SaveLasaGroupCommand(
                "OTHER", "Vinca alkaloids", new DateOnly(2026, 2, 1),
                [new LasaGroupMemberInput(world.ConceptId, null), new LasaGroupMemberInput(world.LookAlikeConceptId, null)],
                Id: group.Id),
            CancellationToken.None);
        Assert.True(renamed.IsFailure);
        Assert.Equal("LasaGroup.CodeIsFixed", renamed.FirstError.Code);
    }

    [Fact]
    public async Task RetiringAGroup_StopsItsAdvisories_KeepsTheRecord_AndFreezesIt()
    {
        var world = await BuildWorldAsync();
        await ApprovedGroupAsync(world);
        var group = Assert.Single((await GroupsHandler().Handle(new LasaGroupsQuery(), CancellationToken.None)).Value);

        var retired = await new RetireLasaGroupCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new RetireLasaGroupCommand(group.Id), CancellationToken.None);
        Assert.True(retired.IsSuccess, retired.IsFailure ? retired.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty((await AdvisoriesHandler().Handle(new LasaAdvisoriesQuery([world.ConceptId]), CancellationToken.None)).Value);

        var kept = Assert.Single((await GroupsHandler().Handle(new LasaGroupsQuery(), CancellationToken.None)).Value);
        Assert.False(kept.IsActive);
        Assert.Equal(new DateOnly(2026, 6, 1), kept.EffectiveTo);

        var again = await new RetireLasaGroupCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, _clock)
            .Handle(new RetireLasaGroupCommand(group.Id), CancellationToken.None);
        Assert.Equal("LasaGroup.AlreadyRetired", again.FirstError.Code);

        var revised = await SaveGroupHandler().Handle(
            new SaveLasaGroupCommand(
                kept.Code, kept.NameEn, kept.EffectiveFrom,
                [new LasaGroupMemberInput(world.ConceptId, null), new LasaGroupMemberInput(world.LookAlikeConceptId, null)],
                Id: kept.Id),
            CancellationToken.None);
        Assert.Equal("LasaGroup.Retired", revised.FirstError.Code);
    }

    [Fact]
    public async Task ASearchResult_LearnsWhatItIsConfusableWith()
    {
        var world = await BuildWorldAsync();
        await ApprovedGroupAsync(world);

        var advisories = await AdvisoriesHandler().Handle(
            new LasaAdvisoriesQuery([world.ConceptId]), CancellationToken.None);

        var advisory = Assert.Single(advisories.Value);
        Assert.Equal("vinCRIStine", advisory.DisplayName);
        Assert.True(advisory.IsApproved);

        // The "did you mean" list: the others in the group, never the medicine itself.
        var other = Assert.Single(advisory.ConfusableWith);
        Assert.Equal(world.LookAlikeConceptId, other.MedicationConceptId);
        Assert.Equal("vinBLAStine", other.DisplayName);

        // A medicine in no group gets no advisory at all rather than an empty one.
        Assert.Empty((await AdvisoriesHandler().Handle(
            new LasaAdvisoriesQuery([world.PlainConceptId]), CancellationToken.None)).Value);
    }

    [Fact]
    public async Task ThePolicy_IsPerClass_AndFallsBackToTheBuiltIn()
    {
        var world = await BuildWorldAsync();

        var builtIn = await PoliciesHandler().Handle(new GetHighAlertPoliciesQuery(), CancellationToken.None);
        Assert.All(builtIn.Value, p => Assert.Equal("BuiltIn", p.Source));

        var saved = await SavePolicyHandler().Handle(
            new SaveHighAlertPolicyCommand(
                null, HighAlertMedicationClass.LookAlikeSoundAlike, HighAlertControl.ExplicitConfirmation, AllowOverride: true),
            CancellationToken.None);

        Assert.True(saved.IsSuccess, saved.IsFailure ? saved.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var configured = await PoliciesHandler().Handle(new GetHighAlertPoliciesQuery(), CancellationToken.None);

        var lookAlike = configured.Value.Single(p => p.MedicationClass == HighAlertMedicationClass.LookAlikeSoundAlike);
        Assert.Equal(HighAlertControl.ExplicitConfirmation, lookAlike.Control);
        Assert.True(lookAlike.AllowOverride);
        Assert.Equal("Enterprise", lookAlike.Source);

        // The other three are untouched: one class's rule is not every class's.
        Assert.Equal(
            HighAlertControl.IndependentDoubleCheck,
            configured.Value.Single(p => p.MedicationClass == HighAlertMedicationClass.HighAlert).Control);

        Assert.NotEqual(Guid.Empty, world.ConceptId);
    }

    // ---- Enforcement at the counter --------------------------------------------------------------

    [Fact]
    public async Task ALookAlike_MustBeConfirmedWhenThePolicyAsksForIt()
    {
        var world = await BuildWorldAsync();
        await ApprovedGroupAsync(world);

        await SavePolicyHandler().Handle(
            new SaveHighAlertPolicyCommand(
                null, HighAlertMedicationClass.LookAlikeSoundAlike, HighAlertControl.ExplicitConfirmation, AllowOverride: false),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await VerifyAsync(world.OrderId);

        var refused = await DispenseAsync(world);
        Assert.True(refused.IsFailure);
        Assert.Equal("Dispense.ExplicitConfirmationRequired", refused.FirstError.Code);
        Assert.Contains("look-alike", refused.FirstError.Message);

        var confirmed = await DispenseAsync(world, lookAlikeConfirmed: true);
        Assert.True(confirmed.IsSuccess, confirmed.IsFailure ? confirmed.FirstError.Message : null);

        // Nothing was overridden, so nothing is on the override report.
        Assert.Empty((await ReportHandler().Handle(new HighAlertOverrideReportQuery(), CancellationToken.None)).Value);
    }

    [Fact]
    public async Task AControlThePolicyAllowsToBeOverridden_IsRecordedOnTheReport()
    {
        var world = await BuildWorldAsync();
        await ApprovedGroupAsync(world);
        var reasonId = await SeedOverrideReasonAsync();

        await SavePolicyHandler().Handle(
            new SaveHighAlertPolicyCommand(
                null, HighAlertMedicationClass.LookAlikeSoundAlike, HighAlertControl.ExplicitConfirmation, AllowOverride: true),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await VerifyAsync(world.OrderId);

        // Refused without a reason, even though the policy allows an override: the reason is the
        // override, not the permission.
        var refused = await DispenseAsync(world);
        Assert.True(refused.IsFailure);
        Assert.Contains("Record an override reason", refused.FirstError.Message);

        var invalidReason = await DispenseAsync(world, overrideReasonItemId: Guid.NewGuid());
        Assert.Equal("Dispense.InvalidHighAlertOverrideReason", invalidReason.FirstError.Code);

        var taken = await DispenseAsync(world, overrideReasonItemId: reasonId, overrideComment: "Lone pharmacist on nights.");
        Assert.True(taken.IsSuccess, taken.IsFailure ? taken.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var report = await ReportHandler().Handle(new HighAlertOverrideReportQuery(), CancellationToken.None);
        var row = Assert.Single(report.Value);

        Assert.Equal(taken.Value, row.DispenseId);
        Assert.Equal(HighAlertMedicationClass.LookAlikeSoundAlike, row.MedicationClass);
        Assert.Equal(HighAlertControl.ExplicitConfirmation, row.Control);
        Assert.Equal(reasonId, row.ReasonItemId);
        Assert.Equal("Lone pharmacist on nights.", row.Comment);
        Assert.Equal(world.PharmacistId, row.OverriddenByUserId);

        // And it is findable by the two things a reviewer filters on.
        Assert.Single((await ReportHandler().Handle(
            new HighAlertOverrideReportQuery(MedicationClass: HighAlertMedicationClass.LookAlikeSoundAlike),
            CancellationToken.None)).Value);

        Assert.Empty((await ReportHandler().Handle(
            new HighAlertOverrideReportQuery(MedicationClass: HighAlertMedicationClass.Controlled),
            CancellationToken.None)).Value);
    }

    [Fact]
    public async Task AHighAlertMedicine_StillNeedsASecondPharmacistUnderTheBuiltInPolicy()
    {
        // The rule that was hard-coded before HIS-086 still holds where nothing is configured.
        var world = await BuildWorldAsync(isHighAlert: true);
        await VerifyAsync(world.OrderId);

        var refused = await DispenseAsync(world);
        Assert.True(refused.IsFailure);
        Assert.Equal("Dispense.DoubleCheckRequired", refused.FirstError.Code);

        // And it cannot be overridden: the built-in policy allows none.
        Assert.DoesNotContain("override", refused.FirstError.Message, StringComparison.OrdinalIgnoreCase);

        var checked_ = await DispenseAsync(world, checkedBy: world.CheckerId);
        Assert.True(checked_.IsSuccess, checked_.IsFailure ? checked_.FirstError.Message : null);
    }

    [Fact]
    public async Task ABarcodePolicy_TakesAScanInsteadOfASecondSignature()
    {
        var world = await BuildWorldAsync(isHighAlert: true);

        await SavePolicyHandler().Handle(
            new SaveHighAlertPolicyCommand(
                null, HighAlertMedicationClass.HighAlert, HighAlertControl.BarcodeConfirmation, AllowOverride: false),
            CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        await VerifyAsync(world.OrderId);

        // A second pharmacist no longer satisfies it -- this facility asked for a scan.
        var refused = await DispenseAsync(world, checkedBy: world.CheckerId);
        Assert.True(refused.IsFailure);
        Assert.Equal("Dispense.BarcodeConfirmationRequired", refused.FirstError.Code);

        var scanned = await DispenseAsync(world, barcodeConfirmed: true);
        Assert.True(scanned.IsSuccess, scanned.IsFailure ? scanned.FirstError.Message : null);
    }

    // ---- Fixture -------------------------------------------------------------------------------------

    private sealed record World(
        Guid OrderId, Guid PatientId, Guid EncounterId, Guid PharmacistId, Guid CheckerId,
        Guid ConceptId, Guid LookAlikeConceptId, Guid PlainConceptId,
        Guid ProductId, Guid ItemId, Guid WarehouseId, Guid LocationId, Guid LotId);

    private async Task<World> BuildWorldAsync(bool isHighAlert = false)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pat@example.test"));
        var checker = AppUser.Create(
            "checker", "hash", PersonName.Create("Chris", "Check"), ContactInfo.Create("chris@example.test"));
        _fixture.DbContext.AppUsers.AddRange(pharmacist, checker);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Admission", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create("IPD", "Inpatient Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create(
            "VINCRIS-1", "Vincristine", catalogs.DoseFormId, catalogs.RouteId, isHighAlert: isHighAlert);
        var lookAlike = MedicationConcept.Create(
            "VINBLAS-1", "Vinblastine", catalogs.DoseFormId, catalogs.RouteId);
        var plain = MedicationConcept.Create(
            "PARA-500", "Paracetamol", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.AddRange(concept, lookAlike, plain);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "VINCRIS-A", "Oncovin", item.Id, 20m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2028, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 500m));

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Vincristine", "1 mg", MedicationRoute.IV, "Weekly",
            new DateOnly(2026, 6, 1), pharmacist.Id, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Vincristine 1 mg", MedicationRoute.IV,
            new DateOnly(2026, 6, 1), _clock.UtcNow, concept.Id);
        order.AssignToLocation(location.Id);
        _fixture.DbContext.PharmacyOrders.Add(order);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return new World(
            order.Id, patient.Id, encounter.Id, pharmacist.Id, checker.Id,
            concept.Id, lookAlike.Id, plain.Id, product.Id, item.Id, warehouse.Id, location.Id, lot.Id);
    }

    private async Task ApprovedGroupAsync(World world)
    {
        var saved = await SaveGroupHandler().Handle(
            new SaveLasaGroupCommand(
                "VINCA", "Vinca alkaloids", new DateOnly(2026, 1, 1),
                [
                    new LasaGroupMemberInput(world.ConceptId, "vinCRIStine", 1),
                    new LasaGroupMemberInput(world.LookAlikeConceptId, "vinBLAStine", 2),
                ]),
            CancellationToken.None);

        Assert.True(saved.IsSuccess, saved.IsFailure ? saved.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var approved = await ApproveGroupHandler().Handle(new ApproveLasaGroupCommand(saved.Value), CancellationToken.None);
        Assert.True(approved.IsSuccess, approved.IsFailure ? approved.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task VerifyAsync(Guid orderId)
    {
        var result = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(orderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Result<Guid>> DispenseAsync(
        World world,
        Guid? checkedBy = null,
        bool barcodeConfirmed = false,
        bool lookAlikeConfirmed = false,
        Guid? overrideReasonItemId = null,
        string? overrideComment = null)
    {
        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 10m, world.LotId)],
                CheckedByUserId: checkedBy,
                BarcodeConfirmedProductIds: barcodeConfirmed ? [world.ProductId] : null,
                LookAlikeConfirmedProductIds: lookAlikeConfirmed ? [world.ProductId] : null,
                HighAlertOverrideReasonItemId: overrideReasonItemId,
                HighAlertOverrideComment: overrideComment),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        return result;
    }

    private async Task<Guid> SeedOverrideReasonAsync()
    {
        var catalog = ClinicalCatalog.Create(
            HighAlertEnforcement.OverrideReasonCatalog, "High-Alert Control Override Reasons", null, null);
        _fixture.DbContext.ClinicalCatalogs.Add(catalog);
        await _fixture.DbContext.SaveChangesAsync();

        var item = ClinicalCatalogItem.Create(catalog.Id, "NO-SECOND-PHARMACIST", "No second pharmacist on duty");
        _fixture.DbContext.ClinicalCatalogItems.Add(item);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return item.Id;
    }

    public void Dispose() => _fixture.Dispose();
}
