using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.Acceptance;
using GreenLand.Application.Features.Pharmacy.ColdChain;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.MedicationCatalog;
using GreenLand.Application.Features.Pharmacy.Pickup;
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
/// The outpatient counter (spec §13, §31; HIS-084): a ticket a waiting room can read without
/// learning anything about anybody, a hand-over that records who took the medicine, and a
/// counselling record that can say "the patient declined" as a first-class outcome.
/// </summary>
public class PickupAndCounselingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private InventoryStockGateway Gateway() => new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    private LotSelectionService LotSelection() =>
        new(_fixture.DbContext, new PharmacyUnitConversionService(_fixture.DbContext), new LotSelectionPolicyResolver(_fixture.DbContext),
            new PharmaceuticalAcceptanceGate(_fixture.DbContext), new ColdChainGate(_fixture.DbContext), _clock);

    private CounselingPolicyResolver Policies() => new(_fixture.DbContext);

    private FinalizeDispenseCommandHandler DispenseHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, Gateway(), new ControlledDrugRegistrar(_fixture.DbContext),
            _fixture.DocumentNumberGenerator, _currentUser, _clock, new PharmacyUnitConversionService(_fixture.DbContext),
            LotSelection(), PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.RefillGate(_fixture, _clock), PharmacyTestData.HighAlertPolicies(_fixture),
            _fixture.ConcurrencyLock);

    private VerifyPharmacyOrderCommandHandler VerifyHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock, Options.Create(new PharmacyOptions()),
            PharmacyTestData.Reservations(_fixture, _clock), PharmacyTestData.DecisionSupport(_fixture), PharmacyTestData.CdsRules(_fixture));

    private IssuePickupTicketCommandHandler IssueHandler() => new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private CallPickupTicketCommandHandler CallHandler() => new(_fixture.UnitOfWork, _fixture.DbContext, _clock);

    private GetPickupQueueQueryHandler QueueHandler() => new(_fixture.DbContext, _clock, Policies());

    private GetPickupBoardQueryHandler BoardHandler() => new(_fixture.DbContext, _clock);

    private RecordHandoverCommandHandler HandoverHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, Policies(), _currentUser, _clock);

    private RecordCounselingCommandHandler CounselingHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private GetCounselingForDispenseQueryHandler CounselingQueryHandler() => new(_fixture.DbContext, Policies());

    private GetMedicationInstructionsQueryHandler InstructionsHandler() => new(_fixture.DbContext);

    private SavePatientLeafletCommandHandler SaveLeafletHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private SavePatientLeafletVersionCommandHandler SaveLeafletVersionHandler() => new(_fixture.DbContext, _fixture.UnitOfWork);

    private DispenseLeafletsQueryHandler DispenseLeafletsHandler() => new(_fixture.DbContext);

    // ---- The nine statuses --------------------------------------------------------------------

    [Fact]
    public void ThePickupStatuses_AreAReadingOfTheOrderStatus_NotASecondStateMachine()
    {
        // Spec §13 names nine. Every one of them is a status PharmacyOrderStatus already has, which
        // is the point: the counter screen and the queue board read the same field.
        Assert.Equal(9, PickupStatuses.Ordered.Count);
        Assert.Equal(PickupStatuses.Ordered.Distinct().Count(), PickupStatuses.Ordered.Count);

        foreach (var status in PickupStatuses.Ordered)
            Assert.True(Enum.IsDefined(status));

        // Only these two mean "come to the counter".
        Assert.True(PickupStatuses.IsCollectable(PharmacyOrderStatus.ReadyForPickup));
        Assert.True(PickupStatuses.IsCollectable(PharmacyOrderStatus.PartiallyDispensed));
        Assert.False(PickupStatuses.IsCollectable(PharmacyOrderStatus.Prepared));
        Assert.False(PickupStatuses.IsCollectable(PharmacyOrderStatus.ReadyForPreparation));

        // Statuses that are not part of the outpatient story are off the queue entirely.
        Assert.False(PickupStatuses.IsPickupStatus(PharmacyOrderStatus.Rejected));
        Assert.False(PickupStatuses.IsPickupStatus(PharmacyOrderStatus.OnHold));
        Assert.False(PickupStatuses.IsPickupStatus(PharmacyOrderStatus.Superseded));
    }

    // ---- Tickets and the board ----------------------------------------------------------------

    [Fact]
    public async Task ATicket_IsIssuedOncePerOrder_AndNumbersRunDailyPerLocation()
    {
        var world = await BuildWorldAsync();

        var first = await IssueHandler().Handle(new IssuePickupTicketCommand(world.OrderId), CancellationToken.None);
        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);
        Assert.Equal("OPD-001", first.Value);

        // Asking again gives the patient back the number they are already holding.
        var again = await IssueHandler().Handle(new IssuePickupTicketCommand(world.OrderId), CancellationToken.None);
        Assert.Equal("OPD-001", again.Value);
        Assert.Equal(1, await _fixture.DbContext.PickupTickets.AsNoTracking().CountAsync());

        var second = await AddOrderAsync(world, "Paracetamol 500 mg");
        var secondTicket = await IssueHandler().Handle(new IssuePickupTicketCommand(second), CancellationToken.None);
        Assert.Equal("OPD-002", secondTicket.Value);
    }

    [Fact]
    public async Task TheWaitingAreaBoard_ShowsTicketsAndReadiness_AndNothingThatIdentifiesAnybody()
    {
        var world = await BuildWorldAsync();
        await IssueHandler().Handle(new IssuePickupTicketCommand(world.OrderId), CancellationToken.None);

        var waiting = await AddOrderAsync(world, "Paracetamol 500 mg");
        await IssueHandler().Handle(new IssuePickupTicketCommand(waiting), CancellationToken.None);

        // The first order is ready; the second is still being prepared.
        await ArrangeOrderAsync(world.OrderId, o =>
        {
            o.MarkReadyForPreparation(_clock.UtcNow);
            o.MarkPrepared(_clock.UtcNow);
            o.MarkReadyForPickup(_clock.UtcNow);
        });

        var board = await BoardHandler().Handle(new GetPickupBoardQuery(world.LocationId), CancellationToken.None);

        Assert.True(board.IsSuccess);
        var ready = Assert.Single(board.Value.Ready);
        Assert.Equal("OPD-001", ready.TicketNumber);
        Assert.True(ready.IsReady);
        Assert.False(ready.IsCalled);

        Assert.Equal("OPD-002", Assert.Single(board.Value.Preparing).TicketNumber);

        // The board's row type carries no patient, no MRN and no medicine: it cannot leak one.
        var properties = typeof(PickupBoardEntryDto).GetProperties().Select(p => p.Name).ToList();
        Assert.Equal(["TicketNumber", "IsReady", "IsCalled", "IssuedAt"], properties);
    }

    [Fact]
    public async Task ACalledTicket_IsMarkedCalled_AndACollectedOneLeavesTheBoard()
    {
        var world = await BuildWorldAsync();
        await IssueHandler().Handle(new IssuePickupTicketCommand(world.OrderId), CancellationToken.None);

        var ticket = await _fixture.DbContext.PickupTickets.AsNoTracking().SingleAsync();
        await CallHandler().Handle(new CallPickupTicketCommand(ticket.Id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var board = await BoardHandler().Handle(new GetPickupBoardQuery(world.LocationId), CancellationToken.None);
        Assert.True(Assert.Single(board.Value.Preparing).IsCalled);

        var dispenseId = await FinalizeAsync(world);
        await HandoverHandler().Handle(
            new RecordHandoverCommand(dispenseId, HandoverRecipientKind.Patient, "Test Patient"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var after = await BoardHandler().Handle(new GetPickupBoardQuery(world.LocationId), CancellationToken.None);
        Assert.Empty(after.Value.Ready);
        Assert.Empty(after.Value.Preparing);
    }

    // ---- Hand-over ----------------------------------------------------------------------------

    [Fact]
    public async Task AHandover_RecordsWhoTookIt_AndARepresentativeMustBeIdentified()
    {
        var world = await BuildWorldAsync();
        await IssueHandler().Handle(new IssuePickupTicketCommand(world.OrderId), CancellationToken.None);
        var dispenseId = await FinalizeAsync(world);
        var (identificationId, relationshipId) = await SeedIdentificationAsync();

        // A representative with nothing checked is refused by the entity's own rule.
        var unidentified = await HandoverHandler().Handle(
            new RecordHandoverCommand(dispenseId, HandoverRecipientKind.Representative, "A Neighbour"),
            CancellationToken.None);

        Assert.True(unidentified.IsFailure);
        Assert.Equal("Handover.Invalid", unidentified.FirstError.Code);

        var handed = await HandoverHandler().Handle(
            new RecordHandoverCommand(
                dispenseId, HandoverRecipientKind.Representative, "A Neighbour",
                IdentificationTypeItemId: identificationId,
                IdentificationReference: "ID-9912",
                RelationshipItemId: relationshipId,
                SignatureDocumentReference: "SIG-2026-0001"),
            CancellationToken.None);

        Assert.True(handed.IsSuccess, handed.IsFailure ? handed.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var record = await _fixture.DbContext.DispenseHandovers.AsNoTracking().SingleAsync();
        Assert.Equal(HandoverRecipientKind.Representative, record.RecipientKind);
        Assert.Equal("ID-9912", record.IdentificationReference);
        Assert.Equal("SIG-2026-0001", record.SignatureDocumentReference);

        // The dispense now carries the hand-over time, and the ticket is collected.
        var dispense = await _fixture.DbContext.Dispenses.AsNoTracking().SingleAsync(d => d.Id == dispenseId);
        Assert.Equal(_clock.UtcNow, dispense.DeliveredAt);
        Assert.NotNull((await _fixture.DbContext.PickupTickets.AsNoTracking().SingleAsync()).CollectedAt);

        // It leaves the counter once.
        var twice = await HandoverHandler().Handle(
            new RecordHandoverCommand(dispenseId, HandoverRecipientKind.Patient, "Test Patient"), CancellationToken.None);
        Assert.Equal("Handover.AlreadyRecorded", twice.FirstError.Code);
    }

    // ---- Counselling ---------------------------------------------------------------------------

    [Fact]
    public async Task CounselingRequiredByPolicy_BlocksTheHandover_AndARefusalSatisfiesIt()
    {
        // A controlled medicine under a policy that blocks: the medicine may not go with the patient
        // until somebody has either counselled them or recorded that they would not be counselled.
        var world = await BuildWorldAsync(isControlled: true);
        await BlockingPolicyAsync();
        var dispenseId = await FinalizeAsync(world);
        var (reasonId, _) = await SeedCounselingCatalogsAsync();

        var requirement = await CounselingQueryHandler().Handle(
            new GetCounselingForDispenseQuery(dispenseId), CancellationToken.None);

        Assert.True(requirement.Value.IsRequired);
        Assert.True(requirement.Value.BlocksHandover);
        Assert.True(requirement.Value.HasControlled);
        Assert.True(requirement.Value.IsFirstFill);
        Assert.Null(requirement.Value.Record);

        var blocked = await HandoverHandler().Handle(
            new RecordHandoverCommand(dispenseId, HandoverRecipientKind.Patient, "Test Patient"), CancellationToken.None);

        Assert.True(blocked.IsFailure);
        Assert.Equal("Handover.CounselingRequired", blocked.FirstError.Code);

        // "The patient said no" is a record, not the absence of one -- and it unblocks the counter.
        var refused = await CounselingHandler().Handle(
            new RecordCounselingCommand(
                dispenseId, CounselingStatus.Refused, CounselingLanguage.English, ReasonItemId: reasonId),
            CancellationToken.None);

        Assert.True(refused.IsSuccess, refused.IsFailure ? refused.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var handed = await HandoverHandler().Handle(
            new RecordHandoverCommand(dispenseId, HandoverRecipientKind.Patient, "Test Patient"), CancellationToken.None);

        Assert.True(handed.IsSuccess, handed.IsFailure ? handed.FirstError.Message : null);
    }

    [Fact]
    public async Task ARefusalWithoutAReason_IsRefused_AndATopicIsCodedNotTyped()
    {
        var world = await BuildWorldAsync(isControlled: true);
        var dispenseId = await FinalizeAsync(world);
        var (reasonId, topicId) = await SeedCounselingCatalogsAsync();

        var validator = new RecordCounselingCommandValidator();

        var noReason = validator.Validate(
            new RecordCounselingCommand(dispenseId, CounselingStatus.Refused, CounselingLanguage.English));
        Assert.False(noReason.IsValid);

        var noTopics = validator.Validate(
            new RecordCounselingCommand(dispenseId, CounselingStatus.Done, CounselingLanguage.Arabic));
        Assert.False(noTopics.IsValid);

        // A topic that is not in the catalogue is refused by the handler, not stored as prose.
        var invalidTopic = await CounselingHandler().Handle(
            new RecordCounselingCommand(
                dispenseId, CounselingStatus.Done, CounselingLanguage.Arabic, TopicItemIds: [Guid.NewGuid()]),
            CancellationToken.None);

        Assert.Equal("Counseling.InvalidTopic", invalidTopic.FirstError.Code);

        var done = await CounselingHandler().Handle(
            new RecordCounselingCommand(
                dispenseId, CounselingStatus.Done, CounselingLanguage.Arabic, TopicItemIds: [topicId, topicId]),
            CancellationToken.None);

        Assert.True(done.IsSuccess, done.IsFailure ? done.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var read = await CounselingQueryHandler().Handle(new GetCounselingForDispenseQuery(dispenseId), CancellationToken.None);
        var record = read.Value.Record;

        Assert.NotNull(record);
        Assert.Equal(CounselingStatus.Done, record!.Status);
        Assert.Equal(CounselingLanguage.Arabic, record.Language);
        Assert.Null(record.ReasonItemId);

        // The same topic twice is one topic.
        var topic = Assert.Single(record.Topics);
        Assert.Equal("DOSE-AND-SCHEDULE", topic.Code);

        // One episode per dispense.
        var second = await CounselingHandler().Handle(
            new RecordCounselingCommand(
                dispenseId, CounselingStatus.Done, CounselingLanguage.English, TopicItemIds: [topicId]),
            CancellationToken.None);

        Assert.Equal("Counseling.AlreadyRecorded", second.FirstError.Code);
        Assert.NotEqual(Guid.Empty, reasonId);
    }

    // ---- The leaflet handed over (spec §31; HIS-119) -----------------------------------------

    [Fact]
    public async Task TheCounsellingRecord_NamesTheExactLeafletVersionHandedOver()
    {
        var world = await BuildWorldAsync();
        var dispenseId = await FinalizeAsync(world);
        var (_, topicId) = await SeedCounselingCatalogsAsync();
        var versionId = await PublishedLeafletAsync(world);

        var done = await CounselingHandler().Handle(
            new RecordCounselingCommand(
                dispenseId, CounselingStatus.Done, CounselingLanguage.English,
                TopicItemIds: [topicId], PatientLeafletVersionId: versionId),
            CancellationToken.None);

        Assert.True(done.IsSuccess, done.IsFailure ? done.FirstError.Message : null);

        var record = (await CounselingQueryHandler().Handle(
            new GetCounselingForDispenseQuery(dispenseId), CancellationToken.None)).Value.Record;

        // The version, not the leaflet: which words the patient was handed is the question somebody
        // asks afterwards, and revising the leaflet must not change the answer.
        Assert.NotNull(record);
        Assert.Equal(versionId, record!.PatientLeafletVersionId);
        Assert.Equal("Warfarin", record.PatientLeafletTitle);
        Assert.Equal(1, record.PatientLeafletVersion);
    }

    [Fact]
    public async Task ACounsellingThatDidNotHappen_CannotHaveHandedOverALeaflet()
    {
        var world = await BuildWorldAsync();
        var dispenseId = await FinalizeAsync(world);
        var (reasonId, _) = await SeedCounselingCatalogsAsync();
        var versionId = await PublishedLeafletAsync(world);

        // Recording a leaflet against a refusal would make the refusal read as a partial success,
        // and the counter would stop chasing it.
        var invalid = new RecordCounselingCommandValidator().Validate(
            new RecordCounselingCommand(
                dispenseId, CounselingStatus.Refused, CounselingLanguage.English,
                ReasonItemId: reasonId, PatientLeafletVersionId: versionId));

        Assert.False(invalid.IsValid);

        // The entity refuses it too, so the rule does not live only in a validator a caller can skip.
        Assert.Throws<ArgumentException>(() => CounselingRecord.Create(
            dispenseId, world.PatientId, world.PharmacistId, CounselingStatus.Refused,
            CounselingLanguage.English, _clock.UtcNow, reasonId, null, versionId));
    }

    [Fact]
    public async Task ADraftLeaflet_CannotBeHandedOver()
    {
        var world = await BuildWorldAsync();
        var dispenseId = await FinalizeAsync(world);
        var (_, topicId) = await SeedCounselingCatalogsAsync();

        var leaflet = await SaveLeafletHandler().Handle(
            new SavePatientLeafletCommand(null, CounselingLanguage.English, "Warfarin", world.ConceptId),
            CancellationToken.None);

        var draft = await SaveLeafletVersionHandler().Handle(
            new SavePatientLeafletVersionCommand(leaflet.Value, null), CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CounselingHandler().Handle(
            new RecordCounselingCommand(
                dispenseId, CounselingStatus.Done, CounselingLanguage.English,
                TopicItemIds: [topicId], PatientLeafletVersionId: draft.Value),
            CancellationToken.None);

        // Checked by the handler rather than trusted from the client: the field's whole value is
        // that it is still true years later.
        Assert.True(result.IsFailure);
        Assert.Equal("Counseling.LeafletNotPublished", result.FirstError.Code);
    }

    [Fact]
    public async Task ADispenseWithNoLeaflet_SaysSoPerMedication_RatherThanReturningNothing()
    {
        var world = await BuildWorldAsync();
        var dispenseId = await FinalizeAsync(world);

        var before = await DispenseLeafletsHandler().Handle(
            new DispenseLeafletsQuery(dispenseId, CounselingLanguage.English), CancellationToken.None);

        var missing = Assert.Single(before.Value);
        Assert.Equal("Amoxicillin 500 mg", missing.MedicationName);
        Assert.Equal(LeafletSelectionOutcome.NoLeafletAtAll, missing.Selection.Outcome);

        await PublishedLeafletAsync(world);

        var after = await DispenseLeafletsHandler().Handle(
            new DispenseLeafletsQuery(dispenseId, CounselingLanguage.English), CancellationToken.None);

        Assert.True(Assert.Single(after.Value).Selection.HasLeaflet);
    }

    [Fact]
    public async Task ThePickupQueue_ShowsTheTicketTheStatusAndWhetherCounselingIsOutstanding()
    {
        var world = await BuildWorldAsync(isControlled: true);
        await BlockingPolicyAsync();
        await IssueHandler().Handle(new IssuePickupTicketCommand(world.OrderId), CancellationToken.None);
        var dispenseId = await FinalizeAsync(world);

        var queue = await QueueHandler().Handle(new GetPickupQueueQuery(world.LocationId), CancellationToken.None);

        var row = Assert.Single(queue.Value);
        Assert.Equal("OPD-001", row.TicketNumber);
        Assert.Equal("Test Patient", row.PatientName);
        Assert.Equal(dispenseId, row.DispenseId);
        Assert.True(row.CounselingRequired);
        Assert.False(row.CounselingRecorded);
        Assert.False(row.IsHandedOver);

        // Collected rows drop off unless asked for.
        var (reasonId, _) = await SeedCounselingCatalogsAsync();
        await CounselingHandler().Handle(
            new RecordCounselingCommand(dispenseId, CounselingStatus.Refused, CounselingLanguage.English, ReasonItemId: reasonId),
            CancellationToken.None);
        await HandoverHandler().Handle(
            new RecordHandoverCommand(dispenseId, HandoverRecipientKind.Patient, "Test Patient"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Empty((await QueueHandler().Handle(new GetPickupQueueQuery(world.LocationId), CancellationToken.None)).Value);

        var withCollected = await QueueHandler().Handle(
            new GetPickupQueueQuery(world.LocationId, IncludeCollected: true), CancellationToken.None);

        var collected = Assert.Single(withCollected.Value);
        Assert.True(collected.IsHandedOver);
        Assert.True(collected.CounselingRecorded);
    }

    // ---- The leaflet ----------------------------------------------------------------------------

    [Fact]
    public async Task TheLeaflet_IsBuiltFromStructuredData_AndFollowsThePatientsLanguage()
    {
        var world = await BuildWorldAsync(isControlled: true, arabicSpeaking: true);
        var dispenseId = await FinalizeAsync(world);

        var arabic = await InstructionsHandler().Handle(
            new GetMedicationInstructionsQuery(dispenseId), CancellationToken.None);

        Assert.True(arabic.IsSuccess, arabic.IsFailure ? arabic.FirstError.Message : null);
        Assert.Equal(CounselingLanguage.Arabic, arabic.Value.Language);
        Assert.True(arabic.Value.IsRightToLeft);

        var line = Assert.Single(arabic.Value.Lines);
        Assert.Equal("أموكسيسيلين ٥٠٠ ملغ", line.MedicationName);
        Assert.Equal("يؤخذ عن طريق الفم", line.RouteInstruction);
        Assert.Contains("الثلاجة", line.StorageInstruction);
        Assert.Contains(line.Precautions, p => p.Contains("مراقب"));
        Assert.NotEmpty(arabic.Value.GeneralAdvice);

        // Asked for in English, the same dispense renders the English sheet.
        var english = await InstructionsHandler().Handle(
            new GetMedicationInstructionsQuery(dispenseId, CounselingLanguage.English), CancellationToken.None);

        Assert.False(english.Value.IsRightToLeft);
        Assert.Equal("Amoxicillin 500 mg", Assert.Single(english.Value.Lines).MedicationName);
        Assert.Contains("fridge", Assert.Single(english.Value.Lines).StorageInstruction);

        // A patient with nothing recorded gets English rather than a guess.
        var patient = await _fixture.DbContext.Patients.SingleAsync(p => p.Id == world.PatientId);
        patient.UpdateExtendedDemographics(null, null, null, null, null, null, null, null, null, null, null, null, null, null);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var noLanguage = await InstructionsHandler().Handle(
            new GetMedicationInstructionsQuery(dispenseId), CancellationToken.None);

        Assert.Equal(CounselingLanguage.English, noLanguage.Value.Language);
        Assert.Equal("Amoxicillin 500 mg", Assert.Single(noLanguage.Value.Lines).MedicationName);
    }

    // ---- Fixture ---------------------------------------------------------------------------------

    private sealed record World(
        Guid OrderId, Guid PatientId, Guid EncounterId, Guid PharmacistId, Guid CheckerId, Guid ConceptId,
        Guid ProductId, Guid ItemId, Guid WarehouseId, Guid LocationId, Guid LotId);

    private async Task<World> BuildWorldAsync(bool isControlled = false, bool arabicSpeaking = false)
    {
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(_fixture);

        var pharmacist = AppUser.Create(
            "pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharmacist@example.test"));
        // A second pharmacist for the independent check a controlled dispense requires (spec §21).
        var checker = AppUser.Create(
            "checker", "hash", PersonName.Create("Chris", "Check"), ContactInfo.Create("checker@example.test"));
        _fixture.DbContext.AppUsers.AddRange(pharmacist, checker);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Female);

        if (arabicSpeaking)
        {
            patient.UpdateExtendedDemographics(
                null, null, null, null, null, null, null, null, "Arabic", null, null, null, null, null);
        }

        _fixture.DbContext.Patients.Add(patient);
        await _fixture.DbContext.SaveChangesAsync();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Medication review", "Main", _clock.UtcNow, providerId: pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        var location = PharmacyLocation.Create(
            "OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id, allowsControlledDrugs: isControlled);
        _fixture.DbContext.PharmacyLocations.Add(location);

        var concept = MedicationConcept.Create(
            "AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId,
            genericNameAr: "أموكسيسيلين ٥٠٠ ملغ",
            isControlled: isControlled,
            controlledCategoryItemId: isControlled ? catalogs.ControlledCategoryId : null,
            requiresRefrigeration: true);
        _fixture.DbContext.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(_fixture);
        await _fixture.DbContext.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-A", "Amoxil", item.Id, 20m);
        _fixture.DbContext.MedicationProducts.Add(product);

        var lot = StockLot.Create(item.Id, "LOT-A", new DateOnly(2028, 1, 31));
        _fixture.DbContext.StockLots.Add(lot);
        await _fixture.DbContext.SaveChangesAsync();

        _fixture.DbContext.StockBalances.Add(StockBalance.Create(
            item.Id, warehouse.Id, null, lot.Id, StockStatus.Available, 500m));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var world = new World(
            Guid.Empty, patient.Id, encounter.Id, pharmacist.Id, checker.Id, concept.Id, product.Id, item.Id,
            warehouse.Id, location.Id, lot.Id);

        return world with { OrderId = await AddOrderAsync(world, "Amoxicillin 500 mg") };
    }

    private async Task<Guid> AddOrderAsync(World world, string display)
    {
        var medicationOrder = MedicationOrder.Create(
            world.PatientId, world.EncounterId, display, "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 1), world.PharmacistId, MedicationSource.Outpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        await _fixture.DbContext.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, world.PatientId, world.EncounterId, display, MedicationRoute.Oral,
            new DateOnly(2026, 6, 1), _clock.UtcNow, world.ConceptId, doseDisplay: "500 mg", frequencyDisplay: "TDS");
        order.AssignToLocation(world.LocationId);
        _fixture.DbContext.PharmacyOrders.Add(order);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return order.Id;
    }

    private async Task ArrangeOrderAsync(Guid orderId, Action<PharmacyOrder> arrange)
    {
        var order = await _fixture.DbContext.PharmacyOrders.SingleAsync(o => o.Id == orderId);
        arrange(order);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<Guid> FinalizeAsync(World world)
    {
        var verified = await VerifyHandler().Handle(
            new VerifyPharmacyOrderCommand(world.OrderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None);

        Assert.True(verified.IsSuccess, verified.IsFailure ? verified.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await DispenseHandler().Handle(
            new FinalizeDispenseCommand(
                world.OrderId, world.LocationId, [new DispenseLineInput(world.ProductId, 20m, world.LotId)],
                CheckedByUserId: world.CheckerId),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task BlockingPolicyAsync()
    {
        _fixture.DbContext.CounselingPolicies.Add(CounselingPolicy.Create(
            null, requireForControlled: true, requireForHighAlert: true, requireForHazardous: true,
            requireForFirstFill: true, blocksHandover: true));

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<(Guid ReasonId, Guid TopicId)> SeedCounselingCatalogsAsync()
    {
        var existingReason = await _fixture.DbContext.ClinicalCatalogItems.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Code == "PATIENT-DECLINED");

        if (existingReason is not null)
        {
            var existingTopic = await _fixture.DbContext.ClinicalCatalogItems.AsNoTracking()
                .FirstAsync(i => i.Code == "DOSE-AND-SCHEDULE");

            return (existingReason.Id, existingTopic.Id);
        }

        var reasons = ClinicalCatalog.Create(RecordCounselingCommand.ReasonCatalog, "Counseling Not Given Reasons", null, null);
        var topics = ClinicalCatalog.Create(RecordCounselingCommand.TopicCatalog, "Counseling Topics", null, null);
        _fixture.DbContext.ClinicalCatalogs.AddRange(reasons, topics);
        await _fixture.DbContext.SaveChangesAsync();

        var reason = ClinicalCatalogItem.Create(reasons.Id, "PATIENT-DECLINED", "Patient declined counselling");
        var topic = ClinicalCatalogItem.Create(topics.Id, "DOSE-AND-SCHEDULE", "Dose and when to take it");
        _fixture.DbContext.ClinicalCatalogItems.AddRange(reason, topic);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return (reason.Id, topic.Id);
    }

    /// <summary>A published English leaflet for the world's medication, and the version id to hand over.</summary>
    private async Task<Guid> PublishedLeafletAsync(World world)
    {
        var leaflet = await SaveLeafletHandler().Handle(
            new SavePatientLeafletCommand(null, CounselingLanguage.English, "Warfarin", world.ConceptId),
            CancellationToken.None);

        Assert.True(leaflet.IsSuccess, leaflet.IsFailure ? leaflet.FirstError.Message : null);

        var attachment = PharmacyAttachment.Create(
            PharmacyAttachmentOwner.PatientLeafletVersion, leaflet.Value,
            PharmacyAttachmentClassification.CounselingMaterial, "warfarin.pdf", "application/pdf", 2048,
            new string('a', 64), "local", "leaflets/warfarin.pdf", world.PharmacistId, _clock.UtcNow);

        _fixture.DbContext.PharmacyAttachments.Add(attachment);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var version = await SaveLeafletVersionHandler().Handle(
            new SavePatientLeafletVersionCommand(leaflet.Value, null, attachment.Id), CancellationToken.None);

        Assert.True(version.IsSuccess, version.IsFailure ? version.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var published = await new PatientLeafletVersionLifecycleHandler(
                _fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new PublishPatientLeafletVersionCommand(version.Value), CancellationToken.None);

        Assert.True(published.IsSuccess, published.IsFailure ? published.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return version.Value;
    }

    private async Task<(Guid IdentificationId, Guid RelationshipId)> SeedIdentificationAsync()
    {
        var identification = ClinicalCatalog.Create(RecordHandoverCommand.IdentificationCatalog, "Identification Types", null, null);
        var relationship = ClinicalCatalog.Create(RecordHandoverCommand.RelationshipCatalog, "Relationship to Patient", null, null);
        _fixture.DbContext.ClinicalCatalogs.AddRange(identification, relationship);
        await _fixture.DbContext.SaveChangesAsync();

        var idItem = ClinicalCatalogItem.Create(identification.Id, "NATIONAL-ID", "National identity card");
        var relItem = ClinicalCatalogItem.Create(relationship.Id, "CARER", "Carer");
        _fixture.DbContext.ClinicalCatalogItems.AddRange(idItem, relItem);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return (idItem.Id, relItem.Id);
    }

    public void Dispose() => _fixture.Dispose();
}
