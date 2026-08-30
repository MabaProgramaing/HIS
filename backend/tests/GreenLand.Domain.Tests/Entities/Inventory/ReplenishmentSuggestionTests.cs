using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

/// <summary>
/// Spec §19.3: a suggestion records the inputs it was computed from, an override preserves the
/// original recommendation and its reason, and a suggestion is never itself a commitment.
/// </summary>
public class ReplenishmentSuggestionTests
{
    private static ReplenishmentSuggestion NewSuggestion(decimal suggested = 80m) =>
        ReplenishmentSuggestion.Create(
            Guid.NewGuid(), Guid.NewGuid(), ReplenishmentAction.PurchaseRequisition,
            suggestedQuantity: suggested,
            quantityOnHand: 20m,
            reorderPoint: 30m,
            parQuantity: 100m,
            safetyStock: 15m,
            averageDailyConsumption: 2.5m,
            consumptionWindowDays: 90,
            leadTimeDays: 14,
            onOrderQuantity: 0m,
            reservedQuantity: 5m,
            leadTimeDemand: 35m);

    [Fact]
    public void ANewSuggestion_IsOpenAndCarriesItsInputs()
    {
        var suggestion = NewSuggestion();

        Assert.Equal(ReplenishmentSuggestionStatus.Suggested, suggestion.Status);
        Assert.Equal(20m, suggestion.QuantityOnHand);
        Assert.Equal(30m, suggestion.ReorderPoint);
        Assert.Equal(100m, suggestion.ParQuantity);
        Assert.Equal(15m, suggestion.SafetyStock);
        Assert.Equal(2.5m, suggestion.AverageDailyConsumption);
        Assert.Equal(90, suggestion.ConsumptionWindowDays);
        Assert.Equal(14, suggestion.LeadTimeDays);
        Assert.Equal(35m, suggestion.LeadTimeDemand);
        Assert.Equal(5m, suggestion.ReservedQuantity);
    }

    [Fact]
    public void ANewSuggestion_RaisesThePlanningSignal()
    {
        var suggestion = NewSuggestion();

        Assert.Single(suggestion.DomainEvents);
    }

    [Fact]
    public void ASuggestion_MustRecommendAPositiveQuantity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NewSuggestion(0m));
    }

    [Fact]
    public void AnInternalTransfer_NeedsASourceWarehouse()
    {
        Assert.Throws<ArgumentException>(() => ReplenishmentSuggestion.Create(
            Guid.NewGuid(), Guid.NewGuid(), ReplenishmentAction.InternalTransfer,
            10m, 5m, 10m, 50m, 5m, 1m, 90, 7, 0m, 0m, 7m));
    }

    // ---- §19.3: an override preserves the original ---------------------------------------------

    [Fact]
    public void Accepting_RecordsTheDraftRequisitionItProduced()
    {
        var requisitionId = Guid.NewGuid();
        var suggestion = NewSuggestion();

        suggestion.Accept(requisitionId);

        Assert.Equal(ReplenishmentSuggestionStatus.Accepted, suggestion.Status);
        Assert.Equal(requisitionId, suggestion.ResultingRequisitionId);
        Assert.Equal(80m, suggestion.EffectiveQuantity);
    }

    [Fact]
    public void Overriding_KeepsTheOriginalRecommendationAlongsideTheNewQuantity()
    {
        // The whole point: without the original, nobody can later tell whether the planner or the
        // formula was closer to right.
        var suggestion = NewSuggestion();

        suggestion.Override(120m, "Two wards are running a vaccination drive next month.", Guid.NewGuid());

        Assert.Equal(80m, suggestion.SuggestedQuantity);
        Assert.Equal(120m, suggestion.OverriddenQuantity);
        Assert.Equal(120m, suggestion.EffectiveQuantity);
        Assert.Equal("Two wards are running a vaccination drive next month.", suggestion.OverrideReason);
        Assert.Equal(ReplenishmentSuggestionStatus.Overridden, suggestion.Status);
    }

    [Fact]
    public void Overriding_RequiresAReason()
    {
        var suggestion = NewSuggestion();

        Assert.Throws<ArgumentException>(() => suggestion.Override(120m, "   ", Guid.NewGuid()));
    }

    [Fact]
    public void Overriding_RequiresAPositiveQuantity()
    {
        var suggestion = NewSuggestion();

        Assert.Throws<ArgumentOutOfRangeException>(() => suggestion.Override(0m, "Not needed.", Guid.NewGuid()));
    }

    [Fact]
    public void Dismissing_RecordsWhy()
    {
        var suggestion = NewSuggestion();

        suggestion.Dismiss("A delivery is already in transit against an earlier order.");

        Assert.Equal(ReplenishmentSuggestionStatus.Dismissed, suggestion.Status);
        Assert.Equal("A delivery is already in transit against an earlier order.", suggestion.OverrideReason);
        Assert.Null(suggestion.ResultingRequisitionId);
    }

    [Fact]
    public void Dismissing_RequiresAReason()
    {
        var suggestion = NewSuggestion();

        Assert.Throws<ArgumentException>(() => suggestion.Dismiss(""));
    }

    [Fact]
    public void ASuggestionAlreadyActedOn_CannotBeActedOnAgain()
    {
        var suggestion = NewSuggestion();
        suggestion.Accept(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => suggestion.Dismiss("Changed my mind."));
        Assert.Throws<InvalidOperationException>(() => suggestion.Override(90m, "Actually more.", Guid.NewGuid()));
    }
}
