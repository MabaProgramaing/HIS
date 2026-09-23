using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Pharmacy.CaseSupply;
using GreenLand.Application.Features.Pharmacy.Cds;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Application.Features.Pharmacy.Destruction;
using GreenLand.Application.Features.Pharmacy.Dispensing;
using GreenLand.Application.Features.Pharmacy.Orders;
using GreenLand.Application.Features.Pharmacy.Verification;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;
using GreenLand.Infrastructure.Repositories;
using GreenLand.Persistence;
using GreenLand.Persistence.Interceptors;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Pharmacy;

/// <summary>
/// Which of the two protections refused the second writer. Both are correct outcomes; what would be
/// wrong is neither firing.
/// </summary>
internal enum ConflictGuard
{
    /// <summary>The concurrency token did it: the UPDATE matched no row and EF threw. This is the 409.</summary>
    Token = 1,

    /// <summary>The aggregate's own state machine did it first ("already closed", "already verified").</summary>
    State = 2,
}

/// <summary>
/// §51's proof that no pharmacy command can silently lose a concurrent edit (HIS-128), driven
/// through the <b>real command handlers</b> rather than through the entities.
///
/// <para>
/// <b>What this adds, and what it deliberately does not repeat.</b> HIS-099 already proved that every
/// entity in the pharmacy schema carries a concurrency token, permanently and by reflection, in
/// <c>PharmacyConcurrencyTokenTests</c>; it also recorded that <c>GlobalExceptionHandler</c> maps
/// <see cref="DbUpdateConcurrencyException"/> to a 409. Neither of those is re-tested here. What
/// nothing covered is the step between them: whether each <b>handler</b> actually writes through the
/// tracked, tokened entity. A handler that read with <c>AsNoTracking</c> and re-attached, or that
/// used <c>ExecuteUpdate</c>, would sail past the guard's reflection sweep and still overwrite a
/// colleague's edit in production.
/// </para>
///
/// <para>
/// <b>Why this is interleaved rather than raced, and why that is stronger.</b> Two writers started on
/// two threads almost always serialise by luck -- the first finishes before the second reads, no
/// conflict occurs, and the test passes for the wrong reason. Ten runs later it fails for nobody's
/// reason. So the collision is <b>constructed</b> instead: two <see cref="ApplicationDbContext"/>
/// instances over one SQLite connection (two scoped contexts, exactly as two concurrent HTTP
/// requests get), the second one loads the row <i>first</i> and holds it at the version it read --
/// a pharmacist with the screen already open -- then the first writer commits, and only then does
/// the second write. EF's identity resolution hands the second handler the instance it is already
/// tracking, stale token and all. That is the production race, every time, with no scheduler
/// involved. The same shape <c>PatientConcurrencyTests</c> uses for §111.
/// </para>
///
/// <para>
/// <b>The result worth reading.</b> Most pharmacy commands turn out to be guarded by their aggregate's
/// own state machine before the token is ever consulted -- a second "close" or "verify" is refused
/// because the record has already moved on. The token is what protects the <b>repeatable</b>
/// commands, the ones a second pharmacist may legitimately run and whose second run would otherwise
/// overwrite the first. Both outcomes are recorded per command as <see cref="ConflictGuard"/>, and
/// the one thing every case asserts is the invariant that matters: the second writer never silently
/// succeeds.
/// </para>
/// </summary>
public sealed class PharmacyWriteConcurrencyTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };

    public PharmacyWriteConcurrencyTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var setup = CreateContext();
        setup.Database.EnsureCreated();
    }

    /// <summary>One scoped context, the way one HTTP request gets one.</summary>
    private ApplicationDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(
                new ChildInsertGuardInterceptor(),
                new AuditableEntitySaveChangesInterceptor(new FakeCurrentUserService(), new FakeDateTimeProvider()),
                new DispatchDomainEventsInterceptor(new NoOpPublisher()))
            .Options)
        ;

    // ---- The harness ---------------------------------------------------------------------------

    /// <summary>
    /// Runs one command twice against the same row from two contexts and returns which protection
    /// refused the second writer. Fails if neither did -- that is the lost edit §51 exists to stop.
    /// </summary>
    /// <param name="preload">Loads the row into the second writer's context before the first writer commits.</param>
    /// <param name="attempt">Runs the command on a context; returns whether the handler reported success.</param>
    private async Task<ConflictGuard> SecondWriterIsRefusedAsync(
        Func<ApplicationDbContext, Task> preload,
        Func<ApplicationDbContext, Task<bool>> attempt)
    {
        await using var first = CreateContext();
        await using var second = CreateContext();

        // The second pharmacist opened the screen first and has been reading it ever since.
        await preload(second);

        Assert.True(await attempt(first), "the first writer should have succeeded");

        try
        {
            var succeeded = await attempt(second);

            Assert.False(
                succeeded,
                "the second writer succeeded against a row the first had already changed -- an edit was lost silently");

            return ConflictGuard.State;
        }
        catch (DbUpdateConcurrencyException)
        {
            // The token did it. This is what GlobalExceptionHandler turns into the 409.
            return ConflictGuard.Token;
        }
    }

    private UnitOfWork Work(ApplicationDbContext db) => new(db);

    // ---- 1-4: the theatre case supply (§14) ------------------------------------------------------

    [Fact]
    public async Task AccountForCaseLine_CannotBeOverwrittenByASecondCounter()
    {
        var world = await BuildWorldAsync();
        var (supplyId, lineId) = await OpenAndIssueAsync(world);

        var guard = await SecondWriterIsRefusedAsync(
            db => db.CaseSupplyLines.FirstAsync(l => l.Id == lineId),
            async db =>
            {
                var result = await new AccountForCaseLineCommandHandler(db, Work(db)).Handle(
                    new AccountForCaseLineCommand(supplyId, lineId, 2m, 1m, 1m, null), CancellationToken.None);
                return result.IsSuccess;
            });

        // Counting is repeatable, so the state machine has no reason to refuse: the token is the only
        // thing standing between two anaesthetists and a count that quietly becomes one of them.
        Assert.Equal(ConflictGuard.Token, guard);
    }

    [Fact]
    public async Task ReconcileCaseSupply_CannotBeRunTwiceAgainstTheSameRecord()
    {
        var world = await BuildWorldAsync();
        var (supplyId, lineId) = await OpenAndIssueAsync(world);
        await AccountAsync(supplyId, lineId);

        var guard = await SecondWriterIsRefusedAsync(
            db => db.CaseSupplies.FirstAsync(s => s.Id == supplyId),
            async db =>
            {
                var result = await new ReconcileCaseSupplyCommandHandler(db, Work(db), _currentUser, _clock).Handle(
                    new ReconcileCaseSupplyCommand(supplyId), CancellationToken.None);
                return result.IsSuccess;
            });

        Assert.True(guard is ConflictGuard.Token or ConflictGuard.State);
    }

    [Fact]
    public async Task CloseCaseSupply_CannotBeClosedTwice()
    {
        var world = await BuildWorldAsync();
        var (supplyId, lineId) = await OpenAndIssueAsync(world);
        await AccountAsync(supplyId, lineId);
        await ReconcileAsync(supplyId);

        var guard = await SecondWriterIsRefusedAsync(
            db => db.CaseSupplies.FirstAsync(s => s.Id == supplyId),
            async db =>
            {
                var result = await new CloseCaseSupplyCommandHandler(db, Work(db), _currentUser, _clock).Handle(
                    new CloseCaseSupplyCommand(supplyId), CancellationToken.None);
                return result.IsSuccess;
            });

        // Closing twice would write the controlled register twice. Either guard is fine; neither is not.
        Assert.True(guard is ConflictGuard.Token or ConflictGuard.State);
    }

    /// <summary>
    /// <b>This test was HIS-128's pin on the gap and is now HIS-159's assertion that it is closed.</b>
    /// It is updated rather than deleted, because what it protects has not changed: two runners adding
    /// two <em>different</em> lines must still both succeed.
    ///
    /// <para>
    /// <c>IssueToCase</c> and <c>AddDestructionLine</c> both <b>add a child row</b>, and inserting a
    /// child does not make EF write the parent — so the parent's <c>RowVersion</c> never rotated and
    /// there was nothing for the token to compare. That is harmless for two appenders. It was not
    /// harmless for the other shape: a writer holding the parent as it was, appending while somebody
    /// else closed it, checked against <b>the state it had loaded</b> and sailed through.
    /// </para>
    ///
    /// <para>
    /// HIS-159 closes that with a <b>conditional</b> touch of the parent rather than a token rotation —
    /// one <c>UPDATE</c> predicated on the parent still being in the state that makes the append legal.
    /// Two appenders both match it, so this test still passes unchanged in its assertions; a stale
    /// appender matches nothing, which is
    /// <see cref="AppendingALine_ToAParentSomebodyElseHasClosed_IsRefused"/>.
    /// </para>
    /// </summary>
    [Fact]
    public async Task TwoRunnersAddingDifferentLines_BothSucceed_BecauseThoseAreNotALostEdit()
    {
        var world = await BuildWorldAsync();
        var (supplyId, _) = await OpenAndIssueAsync(world);

        await using var first = CreateContext();
        await using var second = CreateContext();

        await second.CaseSupplies.FirstAsync(s => s.Id == supplyId);

        var a = await new IssueToCaseCommandHandler(first, Work(first)).Handle(
            new IssueToCaseCommand(supplyId, world.ProductId, 2m), CancellationToken.None);

        var b = await new IssueToCaseCommandHandler(second, Work(second)).Handle(
            new IssueToCaseCommand(supplyId, world.ProductId, 3m), CancellationToken.None);

        // Still both succeed -- but now because the condition they are checked against is "is this
        // record still Open", which they both satisfy, rather than because nothing was checked at all.
        Assert.True(a.IsSuccess, a.IsFailure ? a.FirstError.Message : null);
        Assert.True(b.IsSuccess, b.IsFailure ? b.FirstError.Message : null);
    }

    /// <summary>
    /// The shape HIS-128 could not catch: a writer holding an open parent, appending a line after
    /// somebody else has closed it. Before HIS-159 this succeeded silently and the line landed on a
    /// closed record.
    /// </summary>
    [Fact]
    public async Task AppendingALine_ToAParentSomebodyElseHasClosed_IsRefused()
    {
        var world = await BuildWorldAsync();
        var (supplyId, lineId) = await OpenAndIssueAsync(world);

        await using var appender = CreateContext();

        // The appender loads the PARENT while it is still Open and holds it -- deliberately without
        // its lines, so the handler loads those fresh and the only stale thing in play is the parent's
        // status. Pre-loading the lines too would make a line conflict fire first and this test would
        // pass for the wrong reason.
        await appender.CaseSupplies.FirstAsync(s => s.Id == supplyId);

        // Somebody else moves it on underneath, through the ordinary handlers and their own contexts.
        // Reconciling is enough: it takes the record out of Open, which is the state that makes an
        // append legal.
        await AccountAsync(supplyId, lineId);
        await ReconcileAsync(supplyId);

        var result = await new IssueToCaseCommandHandler(appender, Work(appender)).Handle(
            new IssueToCaseCommand(supplyId, world.ProductId, 2m), CancellationToken.None);

        Assert.True(result.IsFailure, "the line landed on a record that had already been closed");
        Assert.Equal("CaseSupply.WrongStatus", result.FirstError.Code);
    }

    // ---- 5-8: the queue, the clarification, the dispense and the verification ---------------------

    [Fact]
    public async Task AssignOrderToLocation_CannotBeReassignedOverASecondPharmacist()
    {
        var world = await BuildWorldAsync();
        var orderId = await SeedPharmacyOrderAsync(world);

        var guard = await SecondWriterIsRefusedAsync(
            db => db.PharmacyOrders.FirstAsync(o => o.Id == orderId),
            async db =>
            {
                var result = await new AssignOrderToLocationCommandHandler(Work(db), db).Handle(
                    new AssignOrderToLocationCommand(orderId, world.LocationId), CancellationToken.None);
                return result.IsSuccess;
            });

        // Routing is repeatable: a second assignment is a legitimate command, so only the token
        // stops two dispatchers sending the same order to two different rooms.
        Assert.Equal(ConflictGuard.Token, guard);
    }

    [Fact]
    public async Task AnswerClarification_CannotBeAnsweredTwice()
    {
        var world = await BuildWorldAsync();
        var orderId = await SeedPharmacyOrderAsync(world);
        var clarificationId = await SeedClarificationAsync(orderId);

        var guard = await SecondWriterIsRefusedAsync(
            db => db.PrescriberClarifications.FirstAsync(c => c.Id == clarificationId),
            async db =>
            {
                var result = await new AnswerClarificationCommandHandler(Work(db), db, _currentUser, _clock).Handle(
                    new AnswerClarificationCommand(clarificationId, "Reduce to 500 mg."), CancellationToken.None);
                return result.IsSuccess;
            });

        Assert.True(guard is ConflictGuard.Token or ConflictGuard.State);
    }

    [Fact]
    public async Task MarkDispenseDelivered_CannotBeDeliveredTwice()
    {
        var world = await BuildWorldAsync();
        var orderId = await SeedPharmacyOrderAsync(world);
        var dispenseId = await SeedDispenseAsync(world, orderId);

        var guard = await SecondWriterIsRefusedAsync(
            db => db.Dispenses.FirstAsync(d => d.Id == dispenseId),
            async db =>
            {
                var result = await new MarkDispenseDeliveredCommandHandler(Work(db), db, _clock).Handle(
                    new MarkDispenseDeliveredCommand(dispenseId, world.WitnessId), CancellationToken.None);
                return result.IsSuccess;
            });

        Assert.True(guard is ConflictGuard.Token or ConflictGuard.State);
    }

    [Fact]
    public async Task VerifyPharmacyOrder_CannotBeSignedTwiceForTheSameVersion()
    {
        var world = await BuildWorldAsync();
        var orderId = await SeedPharmacyOrderAsync(world);

        var guard = await SecondWriterIsRefusedAsync(
            db => db.PharmacyOrders.FirstAsync(o => o.Id == orderId),
            async db =>
            {
                var result = await Verifier(db).Handle(
                    new VerifyPharmacyOrderCommand(orderId, 1, VerificationOutcome.Verified, null, false, null),
                    CancellationToken.None);
                return result.IsSuccess;
            });

        // Two signatures on one version would each claim to be the clinical check.
        Assert.True(guard is ConflictGuard.Token or ConflictGuard.State);
    }

    // ---- 9-12: controlled destruction, CDS governance and the controlled count --------------------

    [Fact]
    public async Task AuthoriseDestructionBatch_CannotBeAuthorisedTwice()
    {
        var world = await BuildWorldAsync();
        var batchId = await SeedDestructionBatchAsync(world);

        var guard = await SecondWriterIsRefusedAsync(
            db => db.DestructionBatches.FirstAsync(b => b.Id == batchId),
            async db =>
            {
                var result = await new AuthoriseDestructionBatchCommandHandler(db, Work(db), _currentUser, _clock).Handle(
                    new AuthoriseDestructionBatchCommand(batchId, world.WitnessId), CancellationToken.None);
                return result.IsSuccess;
            });

        Assert.True(guard is ConflictGuard.Token or ConflictGuard.State);
    }

    /// <summary>
    /// Two <b>different</b> commands colliding on one row, which is the collision a real pharmacy
    /// actually produces: one pharmacist routes the order while another signs it off. Same row, same
    /// token, and the writer holding the stale copy must still be refused.
    /// </summary>
    [Fact]
    public async Task TwoDifferentCommandsOnOneOrder_TheStaleWriterIsStillRefused()
    {
        var world = await BuildWorldAsync();
        var orderId = await SeedPharmacyOrderAsync(world);

        await using var router = CreateContext();
        await using var verifier = CreateContext();

        // The verifying pharmacist already has the order open.
        await verifier.PharmacyOrders.FirstAsync(o => o.Id == orderId);

        var routed = await new AssignOrderToLocationCommandHandler(Work(router), router).Handle(
            new AssignOrderToLocationCommand(orderId, world.LocationId), CancellationToken.None);
        Assert.True(routed.IsSuccess, routed.IsFailure ? routed.FirstError.Message : null);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => Verifier(verifier).Handle(
            new VerifyPharmacyOrderCommand(orderId, 1, VerificationOutcome.Verified, null, false, null),
            CancellationToken.None));
    }

    [Fact]
    public async Task DecideCdsDemotion_CannotBeDecidedTwice()
    {
        var world = await BuildWorldAsync();
        var proposalId = await SeedCdsDemotionAsync(world);

        var guard = await SecondWriterIsRefusedAsync(
            db => db.CdsDemotionProposals.FirstAsync(p => p.Id == proposalId),
            async db =>
            {
                var result = await new DecideCdsDemotionCommandHandler(
                    new RecordingSender(), db, Work(db), _currentUser, _clock).Handle(
                    new DecideCdsDemotionCommand(proposalId, false, "Keep it loud for now."), CancellationToken.None);
                return result.IsSuccess;
            });

        Assert.True(guard is ConflictGuard.Token or ConflictGuard.State);
    }

    [Fact]
    public async Task CloseControlledReconciliation_CannotBeClosedTwice()
    {
        var world = await BuildWorldAsync();
        var reconciliationId = await SeedControlledReconciliationAsync(world);

        var guard = await SecondWriterIsRefusedAsync(
            db => db.ControlledDrugReconciliations.FirstAsync(r => r.Id == reconciliationId),
            async db =>
            {
                var result = await new CloseControlledReconciliationCommandHandler(Work(db), db, _clock).Handle(
                    new CloseControlledReconciliationCommand(reconciliationId), CancellationToken.None);
                return result.IsSuccess;
            });

        Assert.True(guard is ConflictGuard.Token or ConflictGuard.State);
    }

    // ---- The world -------------------------------------------------------------------------------

    private sealed record World(
        Guid PatientId, Guid EncounterId, Guid SurgeryCaseId, Guid LocationId, Guid ProductId,
        Guid ConceptId, Guid PharmacistId, Guid WitnessId);

    private VerifyPharmacyOrderCommandHandler Verifier(ApplicationDbContext db) =>
        new(Work(db), db, _currentUser, _clock, Options.Create(new PharmacyOptions()),
            PharmacyTestData.Reservations(db, _clock),
            PharmacyTestData.DecisionSupport(db),
            PharmacyTestData.CdsRules(db));

    private async Task<World> BuildWorldAsync()
    {
        await using var db = CreateContext();
        var catalogs = await PharmacyTestData.SeedCatalogsAsync(db);

        var pharmacist = AppUser.Create("pharm", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pharm@example.test"));
        var witness = AppUser.Create("witness", "hash", PersonName.Create("Wil", "Ness"), ContactInfo.Create("witness@example.test"));
        db.AppUsers.AddRange(pharmacist, witness);
        _currentUser.UserId = pharmacist.Id;

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1980, 1, 1), BiologicalSex.Male);
        db.Patients.Add(patient);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();

        var location = PharmacyLocation.Create(
            "MAIN", "Main Pharmacy", PharmacyServiceType.Inpatient, warehouse.Id, allowsControlledDrugs: true);
        db.PharmacyLocations.Add(location);

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Inpatient, "Surgery", "Main", _clock.UtcNow.AddDays(-1), providerId: pharmacist.Id);
        db.Encounters.Add(encounter);
        await db.SaveChangesAsync();

        var surgeryCase = SurgeryCase.Book(
            patient.Id, "Appendicectomy", pharmacist.Id, _clock.UtcNow, encounterId: encounter.Id);
        db.SurgeryCases.Add(surgeryCase);

        var concept = MedicationConcept.Create("AMOX-500", "Amoxicillin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        db.MedicationConcepts.Add(concept);

        var item = await PharmacyTestData.SeedDrugItemAsync(db, "DRUG-1");
        await db.SaveChangesAsync();

        var product = MedicationProduct.Create(concept.Id, "AMOX-P", "Amoxil", item.Id, 1m);
        db.MedicationProducts.Add(product);
        await db.SaveChangesAsync();

        return new World(
            patient.Id, encounter.Id, surgeryCase.Id, location.Id, product.Id, concept.Id, pharmacist.Id, witness.Id);
    }

    private async Task<(Guid SupplyId, Guid LineId)> OpenAndIssueAsync(World world)
    {
        await using var db = CreateContext();

        var opened = await new OpenCaseSupplyCommandHandler(db, Work(db), _currentUser, _clock).Handle(
            new OpenCaseSupplyCommand(world.SurgeryCaseId, world.LocationId), CancellationToken.None);
        Assert.True(opened.IsSuccess, opened.IsFailure ? opened.FirstError.Message : null);

        var issued = await new IssueToCaseCommandHandler(db, Work(db)).Handle(
            new IssueToCaseCommand(opened.Value, world.ProductId, 4m), CancellationToken.None);
        Assert.True(issued.IsSuccess, issued.IsFailure ? issued.FirstError.Message : null);

        return (opened.Value, issued.Value);
    }

    private async Task AccountAsync(Guid supplyId, Guid lineId)
    {
        await using var db = CreateContext();

        var result = await new AccountForCaseLineCommandHandler(db, Work(db)).Handle(
            new AccountForCaseLineCommand(supplyId, lineId, 4m, 0m, 0m, null), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
    }

    private async Task ReconcileAsync(Guid supplyId)
    {
        await using var db = CreateContext();

        var result = await new ReconcileCaseSupplyCommandHandler(db, Work(db), _currentUser, _clock).Handle(
            new ReconcileCaseSupplyCommand(supplyId), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
    }

    private async Task<Guid> SeedPharmacyOrderAsync(World world)
    {
        await using var db = CreateContext();

        var medicationOrder = MedicationOrder.Create(
            world.PatientId, world.EncounterId, "Amoxicillin 500 mg", "500 mg", MedicationRoute.Oral, "TDS",
            new DateOnly(2026, 6, 8), world.PharmacistId, MedicationSource.Inpatient);
        db.MedicationOrders.Add(medicationOrder);
        await db.SaveChangesAsync();

        var order = PharmacyOrder.Create(
            medicationOrder.Id, world.PatientId, world.EncounterId, "Amoxicillin 500 mg", MedicationRoute.Oral,
            new DateOnly(2026, 6, 8), _clock.UtcNow, world.ConceptId);
        db.PharmacyOrders.Add(order);
        await db.SaveChangesAsync();

        return order.Id;
    }

    private async Task<Guid> SeedClarificationAsync(Guid orderId)
    {
        await using var db = CreateContext();

        var clarification = PrescriberClarification.Create(
            orderId, 1, VerificationIssueType.DoseOutOfRange, "Dose seems high?", _currentUser.UserId!.Value,
            _clock.UtcNow, null);
        db.PrescriberClarifications.Add(clarification);
        await db.SaveChangesAsync();

        return clarification.Id;
    }

    private async Task<Guid> SeedDispenseAsync(World world, Guid orderId)
    {
        await using var db = CreateContext();

        var dispense = Dispense.Create(
            "DISP-1", orderId, world.PatientId, world.EncounterId, world.LocationId, world.PharmacistId);

        // MarkDelivered refuses anything not yet dispensed, so the stock commit is driven here
        // rather than through the finalize handler, which would drag in lots, stock and reservations.
        dispense.BeginStockCommit(_clock.UtcNow);
        dispense.CompleteStockCommit(_clock.UtcNow, isComplete: true);

        db.Dispenses.Add(dispense);
        await db.SaveChangesAsync();

        return dispense.Id;
    }

    private async Task<Guid> SeedDestructionBatchAsync(World world)
    {
        await using var db = CreateContext();

        var batch = DestructionBatch.Open(
            "DESTR-1", world.LocationId, DisposalMethod.Incineration, _clock.UtcNow, world.PharmacistId);
        db.DestructionBatches.Add(batch);
        await db.SaveChangesAsync();

        // "An empty batch has nothing to destroy" -- it cannot be authorised without a line.
        var line = await new AddDestructionLineCommandHandler(db, Work(db)).Handle(
            new AddDestructionLineCommand(batch.Id, world.ProductId, 2m, DisposalReason.Expired),
            CancellationToken.None);
        Assert.True(line.IsSuccess, line.IsFailure ? line.FirstError.Message : null);

        return batch.Id;
    }

    private async Task<Guid> SeedCdsDemotionAsync(World world)
    {
        await using var db = CreateContext();

        // The proposer is a foreign key, not a loose Guid.
        var proposal = CdsDemotionProposal.Raise(
            CdsRuleKind.Interaction, VerificationIssueSeverity.Contraindicated, true,
            VerificationIssueSeverity.Significant, false,
            new DateOnly(2026, 5, 1), new DateOnly(2026, 6, 1), 400, 396, 0.99m,
            world.PharmacistId, _clock.UtcNow);
        db.CdsDemotionProposals.Add(proposal);
        await db.SaveChangesAsync();

        return proposal.Id;
    }

    private async Task<Guid> SeedControlledReconciliationAsync(World world)
    {
        await using var db = CreateContext();

        var reconciliation = ControlledDrugReconciliation.Create(
            "CDR-1", world.LocationId, world.ConceptId, world.ProductId,
            _clock.UtcNow.AddDays(-1), _clock.UtcNow, 10m, 8m, 8m, world.PharmacistId, world.WitnessId);
        db.ControlledDrugReconciliations.Add(reconciliation);
        await db.SaveChangesAsync();

        return reconciliation.Id;
    }

    public void Dispose() => _connection.Dispose();
}
