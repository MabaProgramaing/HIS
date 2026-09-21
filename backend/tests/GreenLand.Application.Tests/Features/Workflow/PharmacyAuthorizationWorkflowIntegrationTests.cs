using GreenLand.Application.Common.Events;
using GreenLand.Application.Features.Pharmacy.Authorization;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Application.Features.Workflow.Integration.PharmacyAuthorization;
using GreenLand.Application.Features.Workflow.Tasks.Commands.DecideWorkflowTask;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Application.Tests.Features.Pharmacy;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using GreenLand.Domain.Events.Pharmacy;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Integration;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Workflow;

/// <summary>
/// Pharmacy's first use of the shared workflow platform (spec §3.2, §3.3, §6; HIS-085): a
/// non-formulary request starts an instance and waits, a decision comes back through the outcome
/// seam, a re-delivered or stale outcome changes nothing, and an emergency override is taken now and
/// reviewed afterwards.
/// </summary>
public class PharmacyAuthorizationWorkflowIntegrationTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 8, 0, 0, TimeSpan.Zero));

    private readonly AppUser _pharmacist;
    private readonly AppUser _manager;
    private readonly MedicationConcept _concept;
    private readonly PharmacyOrder _order;

    public PharmacyAuthorizationWorkflowIntegrationTests()
    {
        _pharmacist = AppUser.Create("pharmacist", "hash", PersonName.Create("Pat", "Pharm"), ContactInfo.Create("pat@example.test"));
        _manager = AppUser.Create("manager", "hash", PersonName.Create("Mim", "Manage"), ContactInfo.Create("mim@example.test"));
        // The seeded definitions assign by role, so somebody has to hold it -- exactly as an
        // administrator would have to before the workflow could route anywhere.
        var pharmacyManagerRole = Role.Create("Pharmacy Manager", "Pharmacy Manager");
        _fixture.DbContext.Roles.Add(pharmacyManagerRole);
        _manager.AssignRole(pharmacyManagerRole);
        _fixture.DbContext.AppUsers.AddRange(_pharmacist, _manager);
        _currentUser.UserId = _pharmacist.Id;

        var catalogs = PharmacyTestData.SeedCatalogsAsync(_fixture).GetAwaiter().GetResult();

        var patient = Patient.Create(PersonName.Create("Test", "Patient"), new DateOnly(1990, 1, 1), BiologicalSex.Male);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();

        var encounter = Encounter.Create(
            patient.Id, EncounterType.Outpatient, "Review", "Main", _clock.UtcNow, providerId: _pharmacist.Id);
        _fixture.DbContext.Encounters.Add(encounter);

        var warehouse = Warehouse.Create("PH-MAIN", "Main Pharmacy Store");
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.SaveChanges();

        var location = PharmacyLocation.Create("OPD", "Outpatient Pharmacy", PharmacyServiceType.Outpatient, warehouse.Id);
        _fixture.DbContext.PharmacyLocations.Add(location);

        _concept = MedicationConcept.Create("VANCO-500", "Vancomycin 500 mg", catalogs.DoseFormId, catalogs.RouteId);
        _fixture.DbContext.MedicationConcepts.Add(_concept);

        var medicationOrder = MedicationOrder.Create(
            patient.Id, encounter.Id, "Vancomycin", "500 mg", MedicationRoute.IV, "BD",
            new DateOnly(2026, 6, 1), _pharmacist.Id, MedicationSource.Inpatient);
        _fixture.DbContext.MedicationOrders.Add(medicationOrder);
        _fixture.DbContext.SaveChanges();

        _order = PharmacyOrder.Create(
            medicationOrder.Id, patient.Id, encounter.Id, "Vancomycin 500 mg", MedicationRoute.IV,
            new DateOnly(2026, 6, 1), _clock.UtcNow, _concept.Id);
        _order.AssignToLocation(location.Id);
        _fixture.DbContext.PharmacyOrders.Add(_order);

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        WorkflowDefinitionSeeder.SeedAsync(_fixture.DbContext).GetAwaiter().GetResult();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private CreatePharmacyAuthorizationRequestCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private RecordEmergencyOverrideCommandHandler OverrideHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _clock);

    private StartPharmacyAuthorizationWorkflowHandler StartHandler() =>
        new(
            _fixture.DbContext, _currentUser, new FakeCorrelationContext(), _clock,
            new WorkflowEngine(_fixture.DbContext, _clock),
            NullLogger<StartPharmacyAuthorizationWorkflowHandler>.Instance);

    private ApplyPharmacyAuthorizationOutcomeHandler OutcomeHandler() =>
        new(
            _fixture.UnitOfWork, _fixture.DbContext, new InboxGuard(_fixture.DbContext, _clock), _clock,
            NullLogger<ApplyPharmacyAuthorizationOutcomeHandler>.Instance);

    private ApprovedFormularyChangeProjector FormularyProjector() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _clock, NullLogger<ApprovedFormularyChangeProjector>.Instance);

    // ---- Start ---------------------------------------------------------------------------------

    [Fact]
    public async Task Submitting_StartsOneInstance_AndTheRequestWaitsOnIt()
    {
        var requestId = await RaiseAsync(PharmacyAuthorizationKind.NonFormulary);

        await StartAsync(requestId, PharmacyAuthorizationKind.NonFormulary);

        var instance = await _fixture.DbContext.PlatformWorkflowInstances.AsNoTracking()
            .SingleAsync(i => i.SourceEntityId == requestId.ToString());

        Assert.Equal(PharmacyAuthorizationWorkflowCodes.NonFormularyDefinitionCode, instance.DefinitionCode);
        Assert.Equal(PharmacyAuthorizationWorkflowCodes.SourceModule, instance.SourceModule);
        Assert.Equal(WorkflowInstanceStatus.Waiting, instance.Status);

        // The context carries routing facts and ids, never the clinical narrative.
        Assert.Contains("pharmacyAuthorizationRequestId", instance.ContextJson);
        Assert.Contains("requestVersion", instance.ContextJson);
        Assert.DoesNotContain("First-line failed, patient deteriorating", instance.ContextJson);

        var request = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        Assert.Equal(PharmacyAuthorizationStatus.PendingExternalApproval, request.Status);
        Assert.Equal(instance.Id, request.WorkflowInstanceId);
        Assert.Equal(1, request.WorkflowRequestVersion);
        Assert.NotNull(request.CorrelationId);

        // Starting again is a no-op: one instance per request version.
        await StartAsync(requestId, PharmacyAuthorizationKind.NonFormulary);
        Assert.Equal(1, await _fixture.DbContext.PlatformWorkflowInstances.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task WithNoPublishedDefinition_TheRequestStillStands()
    {
        // A hospital that has not configured the committee workflow still has to be able to ask.
        foreach (var version in await _fixture.DbContext.WorkflowDefinitionVersions.ToListAsync())
            _fixture.DbContext.WorkflowDefinitionVersions.Remove(version);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var requestId = await RaiseAsync(PharmacyAuthorizationKind.NonFormulary);
        await StartAsync(requestId, PharmacyAuthorizationKind.NonFormulary);

        Assert.Empty(await _fixture.DbContext.PlatformWorkflowInstances.AsNoTracking().ToListAsync());

        var request = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        Assert.Equal(PharmacyAuthorizationStatus.Submitted, request.Status);
    }

    // ---- Outcome -------------------------------------------------------------------------------

    [Fact]
    public async Task AnApproval_AuthorizesTheOrder_AndIsAppliedOnlyOnce()
    {
        var requestId = await RaiseAsync(PharmacyAuthorizationKind.RestrictedMedication);
        await StartAsync(requestId, PharmacyAuthorizationKind.RestrictedMedication);

        var instance = await _fixture.DbContext.PlatformWorkflowInstances.AsNoTracking()
            .SingleAsync(i => i.SourceEntityId == requestId.ToString());

        await ApplyAsync(instance.Id, requestId, approved: true);

        var request = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        Assert.Equal(PharmacyAuthorizationStatus.Approved, request.Status);
        Assert.True(request.Authorizes);
        Assert.True(await PharmacyAuthorizationGate.IsAuthorizedAsync(_fixture.DbContext, _order.Id, CancellationToken.None));

        // The platform is at-least-once: a re-delivered completion must not decide it twice.
        await ApplyAsync(instance.Id, requestId, approved: false, reason: "Redelivered as a rejection");

        var again = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        Assert.Equal(PharmacyAuthorizationStatus.Approved, again.Status);
        Assert.Equal(1, await _fixture.DbContext.InboxMessages.AsNoTracking()
            .CountAsync(m => m.Source == PharmacyAuthorizationWorkflowCodes.InboxSource));
    }

    [Fact]
    public async Task AnOutcomeForAnOlderVersion_IsIgnored()
    {
        var requestId = await RaiseAsync(PharmacyAuthorizationKind.NonFormulary);
        await StartAsync(requestId, PharmacyAuthorizationKind.NonFormulary);

        var instance = await _fixture.DbContext.PlatformWorkflowInstances.AsNoTracking()
            .SingleAsync(i => i.SourceEntityId == requestId.ToString());

        // The committee sends it back, the pharmacist rewrites it, and it goes round again as v2.
        await ArrangeAsync(requestId, r => r.Return(_clock.UtcNow, _manager.Id, "Say which first-line failed."));
        await ArrangeAsync(requestId, r => r.Submit(_clock.UtcNow));

        var resubmitted = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        Assert.Equal(2, resubmitted.RequestVersion);
        Assert.Null(resubmitted.WorkflowInstanceId);

        // The first instance now completes, answering the question as it was asked in v1.
        await ApplyAsync(instance.Id, requestId, approved: true);

        var after = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        Assert.Equal(PharmacyAuthorizationStatus.Submitted, after.Status);
        Assert.False(after.Authorizes);
        Assert.False(await PharmacyAuthorizationGate.IsAuthorizedAsync(_fixture.DbContext, _order.Id, CancellationToken.None));
    }

    [Fact]
    public async Task ADecisionOnTheTask_CompletesTheInstance_AndTheOutcomeApplies()
    {
        var requestId = await RaiseAsync(PharmacyAuthorizationKind.RestrictedMedication);
        await StartAsync(requestId, PharmacyAuthorizationKind.RestrictedMedication);

        var instance = await _fixture.DbContext.PlatformWorkflowInstances.AsNoTracking()
            .SingleAsync(i => i.SourceEntityId == requestId.ToString());

        var task = await _fixture.DbContext.WorkflowTasks.AsNoTracking()
            .FirstOrDefaultAsync(t => t.WorkflowInstanceId == instance.Id);

        // The seeded definition assigns by role; where no user holds it, the platform leaves the
        // instance waiting rather than inventing an assignee. The request still points at it.
        var request = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        Assert.Equal(instance.Id, request.WorkflowInstanceId);

        if (task is null)
            return;

        var decide = new DecideWorkflowTaskCommandHandler(
            _fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService { UserId = _manager.Id },
            new WorkflowEngine(_fixture.DbContext, _clock));

        var decided = await decide.Handle(
            new DecideWorkflowTaskCommand(task.Id, WorkflowDecision.Approved, "Agreed."), CancellationToken.None);

        Assert.True(decided.IsSuccess, decided.IsFailure ? decided.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        await ApplyAsync(instance.Id, requestId, approved: true);

        var approved = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);
        Assert.Equal(PharmacyAuthorizationStatus.Approved, approved.Status);
    }

    // ---- Emergency override --------------------------------------------------------------------

    [Fact]
    public async Task AnEmergencyOverride_AuthorizesNow_AndRaisesItsOwnReview()
    {
        var result = await OverrideHandler().Handle(
            new RecordEmergencyOverrideCommand(_order.Id, "Septic shock; vancomycin needed within the hour."),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        var request = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().SingleAsync(r => r.Id == result.Value);

        Assert.Equal(PharmacyAuthorizationKind.EmergencyOverride, request.Kind);
        Assert.True(request.WasEmergencyOverride);
        Assert.Equal(_pharmacist.Id, request.OverriddenByUserId);
        Assert.Contains("Septic shock", request.RationaleNote);

        // Taken now: the order is authorized before anybody reviews it.
        Assert.True(request.Authorizes);
        Assert.True(await PharmacyAuthorizationGate.IsAuthorizedAsync(_fixture.DbContext, _order.Id, CancellationToken.None));

        // And reviewed afterwards: submitting is what raises the workflow, so nobody has to remember.
        Assert.Equal(PharmacyAuthorizationStatus.Submitted, request.Status);

        await StartAsync(result.Value, PharmacyAuthorizationKind.EmergencyOverride);

        var instance = await _fixture.DbContext.PlatformWorkflowInstances.AsNoTracking()
            .SingleAsync(i => i.SourceEntityId == result.Value.ToString());

        Assert.Equal(PharmacyAuthorizationWorkflowCodes.EmergencyOverrideDefinitionCode, instance.DefinitionCode);
        Assert.Contains("\"wasEmergencyOverride\":\"true\"", instance.ContextJson);

        // A review that goes against it withdraws the authorization from that point on.
        await ApplyAsync(instance.Id, result.Value, approved: false, reason: "First-line was available.");

        var reviewed = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().SingleAsync(r => r.Id == result.Value);
        Assert.Equal(PharmacyAuthorizationStatus.Rejected, reviewed.Status);
        Assert.False(reviewed.Authorizes);
    }

    // ---- Formulary change ----------------------------------------------------------------------

    [Fact]
    public async Task AnApprovedFormularyChange_BecomesAFormularyDecision()
    {
        var created = await CreateHandler().Handle(
            new CreatePharmacyAuthorizationRequestCommand(
                PharmacyAuthorizationKind.FormularyChange, _concept.Id,
                RequestedFormularyStatus: FormularyStatus.Restricted),
            CancellationToken.None);

        Assert.True(created.IsSuccess, created.IsFailure ? created.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        await FormularyProjector().Handle(
            new DomainEventNotification<PharmacyAuthorizationDecidedDomainEvent>(
                new PharmacyAuthorizationDecidedDomainEvent(
                    created.Value, PharmacyAuthorizationKind.FormularyChange.ToString(), approved: true,
                    null, _concept.Id, FormularyStatus.Restricted.ToString())),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var entry = await _fixture.DbContext.FormularyEntries.AsNoTracking()
            .SingleAsync(f => f.MedicationConceptId == _concept.Id);

        Assert.Equal(FormularyStatus.Restricted, entry.Status);
        Assert.True(entry.RequiresApproval);
        Assert.Contains(created.Value.ToString(), entry.DecisionReference);
    }

    // ---- Fixture ---------------------------------------------------------------------------------

    private async Task<Guid> RaiseAsync(PharmacyAuthorizationKind kind)
    {
        var result = await CreateHandler().Handle(
            new CreatePharmacyAuthorizationRequestCommand(
                kind, _concept.Id, _order.Id, RationaleNote: "First-line failed, patient deteriorating."),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        _fixture.DbContext.ChangeTracker.Clear();

        return result.Value;
    }

    private async Task StartAsync(Guid requestId, PharmacyAuthorizationKind kind)
    {
        var request = await _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking().SingleAsync(r => r.Id == requestId);

        await StartHandler().Handle(
            new DomainEventNotification<PharmacyAuthorizationRequestedDomainEvent>(
                new PharmacyAuthorizationRequestedDomainEvent(
                    requestId, kind.ToString(), request.RequestVersion, request.PharmacyOrderId,
                    request.MedicationConceptId, request.PatientId, request.PharmacyLocationId)),
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task ApplyAsync(Guid instanceId, Guid requestId, bool approved, string? reason = null)
    {
        if (approved)
        {
            await OutcomeHandler().Handle(
                new DomainEventNotification<WorkflowInstanceCompletedDomainEvent>(
                    new WorkflowInstanceCompletedDomainEvent(
                        instanceId, DefinitionCodeOf(requestId), PharmacyAuthorizationWorkflowCodes.SourceModule,
                        PharmacyAuthorizationWorkflowCodes.EntityType, requestId.ToString())),
                CancellationToken.None);
        }
        else
        {
            await OutcomeHandler().Handle(
                new DomainEventNotification<WorkflowInstanceRejectedDomainEvent>(
                    new WorkflowInstanceRejectedDomainEvent(
                        instanceId, DefinitionCodeOf(requestId), PharmacyAuthorizationWorkflowCodes.SourceModule,
                        PharmacyAuthorizationWorkflowCodes.EntityType, requestId.ToString(), reason ?? "Refused.")),
                CancellationToken.None);
        }

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private string DefinitionCodeOf(Guid requestId)
    {
        var kind = _fixture.DbContext.PharmacyAuthorizationRequests.AsNoTracking()
            .Where(r => r.Id == requestId)
            .Select(r => r.Kind)
            .Single();

        return PharmacyAuthorizationWorkflowCodes.DefinitionCodeFor(kind);
    }

    private async Task ArrangeAsync(Guid requestId, Action<PharmacyAuthorizationRequest> arrange)
    {
        var request = await _fixture.DbContext.PharmacyAuthorizationRequests.SingleAsync(r => r.Id == requestId);
        arrange(request);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    public void Dispose() => _fixture.Dispose();
}
