using GreenLand.Application.Features.Inventory.PurchaseRequisitions;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory.PurchaseRequisitions;

/// <summary>
/// Spec §6.1 / §6.2 (P51): a requisition is a demand document that never moves stock; submit routes
/// it for approval (inline when no workflow definition is published); the approval outcome is
/// idempotent; a rejected requisition stays historically visible.
/// </summary>
public class PurchaseRequisitionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly FakeCurrentUserService _currentUser = new() { UserId = Guid.NewGuid() };
    private readonly Guid _facilityId;
    private readonly Guid _warehouseId;
    private readonly Guid _itemId;
    private readonly Guid _uomId;

    public PurchaseRequisitionTests()
    {
        var organization = Organization.Create("ORG", "Organization");
        var facility = Facility.Create(organization.Id, "FAC", "Facility", FacilityType.Hospital);
        var category = ItemCategory.Create("CAT", "Category");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITM", "Item", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH", "Warehouse");
        _fixture.DbContext.AddRange(organization, facility, category, uom, item, warehouse);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
        _facilityId = facility.Id;
        _warehouseId = warehouse.Id;
        _itemId = item.Id;
        _uomId = uom.Id;
    }

    private CreatePurchaseRequisitionCommandHandler CreateHandler() =>
        new(_fixture.UnitOfWork, _fixture.DbContext, _currentUser, _fixture.DocumentNumberGenerator);

    private async Task<Guid> CreateRequisition()
    {
        var result = await CreateHandler().Handle(
            new CreatePurchaseRequisitionCommand(
                _facilityId, _warehouseId, "Ward restock", PurchaseRequisitionPriority.Routine,
                [new PurchaseRequisitionLineInput(_itemId, 10m, _uomId, 5m, null, "Low stock",
                    PurchaseRequisitionLineUrgency.Routine, null, null, null, null)]),
            CancellationToken.None);
        Assert.True(result.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();
        return result.Value;
    }

    [Fact]
    public async Task Create_ComputesEstimatedTotal_AndStartsInDraft()
    {
        var id = await CreateRequisition();

        var req = await _fixture.DbContext.PurchaseRequisitions.Include(r => r.Lines).SingleAsync(r => r.Id == id);
        Assert.Equal(PurchaseRequisitionStatus.Draft, req.Status);
        Assert.Equal(50m, req.EstimatedTotal);
        Assert.Equal(_currentUser.UserId, req.RequestorId);
        Assert.Empty(await _fixture.DbContext.InventoryTransactions.ToListAsync());
    }

    [Fact]
    public async Task Submit_ThenApproveOutcome_IsIdempotent()
    {
        var id = await CreateRequisition();

        var submit = new SubmitPurchaseRequisitionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        Assert.True((await submit.Handle(new SubmitPurchaseRequisitionCommand(id), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // No published definition in the fixture → stays Submitted, approved inline.
        var status = await _fixture.DbContext.PurchaseRequisitions.Where(r => r.Id == id).Select(r => r.Status).SingleAsync();
        Assert.Equal(PurchaseRequisitionStatus.Submitted, status);

        var outcome = new RecordPurchaseRequisitionApprovalOutcomeCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        Assert.True((await outcome.Handle(
            new RecordPurchaseRequisitionApprovalOutcomeCommand(id, PurchaseRequisitionDecision.Approve, "OK"), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        // Replay: same command again is a no-op success, status unchanged.
        Assert.True((await outcome.Handle(
            new RecordPurchaseRequisitionApprovalOutcomeCommand(id, PurchaseRequisitionDecision.Reject, "late"), CancellationToken.None)).IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var finalStatus = await _fixture.DbContext.PurchaseRequisitions.Where(r => r.Id == id).Select(r => r.Status).SingleAsync();
        Assert.Equal(PurchaseRequisitionStatus.Approved, finalStatus);
    }

    [Fact]
    public async Task Reject_KeepsTheRequisitionVisibleWithTheReason()
    {
        var id = await CreateRequisition();
        var submit = new SubmitPurchaseRequisitionCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        await submit.Handle(new SubmitPurchaseRequisitionCommand(id), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var outcome = new RecordPurchaseRequisitionApprovalOutcomeCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);
        await outcome.Handle(
            new RecordPurchaseRequisitionApprovalOutcomeCommand(id, PurchaseRequisitionDecision.Reject, "Budget frozen"), CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var req = await _fixture.DbContext.PurchaseRequisitions.SingleAsync(r => r.Id == id);
        Assert.Equal(PurchaseRequisitionStatus.Rejected, req.Status);
        Assert.Equal("Budget frozen", req.ApprovalNote);
    }

    [Fact]
    public async Task ControlledItem_SetsTheRoutingFlag()
    {
        var drug = Item.Create("DRUG", "Controlled drug", await CategoryIdAsync(), _uomId, type: ItemType.Drug);
        _fixture.DbContext.Items.Add(drug);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await CreateHandler().Handle(
            new CreatePurchaseRequisitionCommand(
                _facilityId, _warehouseId, null, PurchaseRequisitionPriority.Urgent,
                [new PurchaseRequisitionLineInput(drug.Id, 2m, _uomId, null, null, null,
                    PurchaseRequisitionLineUrgency.Urgent, null, null, null, null)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var req = await _fixture.DbContext.PurchaseRequisitions.SingleAsync(r => r.Id == result.Value);
        Assert.True(req.HasControlledItem);
    }

    private async Task<Guid> CategoryIdAsync() =>
        await _fixture.DbContext.ItemCategories.Select(c => c.Id).FirstAsync();

    public void Dispose() => _fixture.Dispose();
}
