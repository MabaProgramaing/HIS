using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One lot's share of a dispense line (spec §10, §39; HIS-106).
///
/// <para>
/// Before this, a dispense line drew from exactly one lot, so a line for 30 tablets with 20 in the
/// oldest lot and 10 in the next was refused by Inventory — the pharmacist's answer was to split the
/// line by hand, or to reach past the oldest lot and break FEFO. Neither is what a pharmacy does with
/// a short lot.
/// </para>
///
/// <para>
/// The line keeps its single-lot columns as a snapshot of the <em>primary</em> lot, so every reader
/// written before this still sees a real lot rather than a null. These rows are the complete
/// picture, and anything that asks "who received this lot" has to read them: see
/// <c>DispenseLine.StockLotId</c>'s own remark.
/// </para>
/// </summary>
public sealed class LotAllocation : AuditableEntity
{
    public Guid DispenseLineId { get; private set; }

    public Guid StockLotId { get; private set; }

    /// <summary>Snapshotted from the lot at issue, like the line's own: the ledger is the authority, but a recall read in five years must not depend on the lot row still existing.</summary>
    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    /// <summary>Stock units drawn from this lot. The allocations of a line sum to the line's stock quantity.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>Where this lot sat in the policy's ranking. 1 is the lot the policy wanted first, which is what makes a FEFO breach visible after the fact.</summary>
    public int Rank { get; private set; }

    /// <summary>The Inventory issue for this lot's share. One per allocation: the ledger records a movement per lot, never a blended one.</summary>
    public Guid? InventoryTransactionId { get; private set; }

    private LotAllocation()
    {
    }

    public static LotAllocation Create(
        Guid dispenseLineId,
        Guid stockLotId,
        decimal quantity,
        int rank,
        string? lotNumber = null,
        DateOnly? expiryDate = null)
    {
        if (dispenseLineId == Guid.Empty)
            throw new ArgumentException("An allocation belongs to a dispense line.", nameof(dispenseLineId));

        if (stockLotId == Guid.Empty)
            throw new ArgumentException("An allocation is a share of a specific lot.", nameof(stockLotId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "An allocation of nothing is not an allocation.");

        if (rank < 1)
            throw new ArgumentOutOfRangeException(nameof(rank), "Ranks start at 1.");

        return new LotAllocation
        {
            DispenseLineId = dispenseLineId,
            StockLotId = stockLotId,
            Quantity = quantity,
            Rank = rank,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
        };
    }

    public void AttachInventoryTransaction(Guid inventoryTransactionId)
    {
        if (inventoryTransactionId == Guid.Empty)
            throw new ArgumentException("An inventory transaction is required.", nameof(inventoryTransactionId));

        if (InventoryTransactionId is not null)
            throw new InvalidOperationException("This allocation has already been issued.");

        InventoryTransactionId = inventoryTransactionId;
    }

    public void StampLot(string? lotNumber, DateOnly? expiryDate)
    {
        LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? LotNumber : lotNumber.Trim();
        ExpiryDate = expiryDate ?? ExpiryDate;
    }
}

/// <summary>What one lot can contribute, as the ranked suggestion already knows it.</summary>
public sealed record LotCandidate(Guid StockLotId, decimal AvailableQuantity, int Rank, string? LotNumber, DateOnly? ExpiryDate);

/// <summary>One lot's share of a requested quantity.</summary>
public sealed record LotShare(Guid StockLotId, decimal Quantity, int Rank, string? LotNumber, DateOnly? ExpiryDate);

/// <summary>
/// The split, and the refusal. Exactly one of <see cref="Shares"/> and <see cref="Shortfall"/> is
/// meaningful: either the quantity is filled or it is not, and a partial fill is never returned as a
/// success.
/// </summary>
public sealed record LotAllocationResult(IReadOnlyList<LotShare> Shares, decimal Shortfall)
{
    public bool IsComplete => Shortfall == 0m;
}

/// <summary>
/// Filling a quantity from ranked lots (spec §10; HIS-106).
///
/// The rule is deliberately dull: take from the lots in the order the policy ranked them, as much
/// from each as it has, until the quantity is met. FEFO is not re-decided here — the ranking arrives
/// already carrying the facility's lot-selection policy, its shelf-life margin and its eligibility
/// blocks, and this only respects that order.
/// </summary>
public static class LotAllocator
{
    /// <summary>
    /// Fills <paramref name="requestedQuantity"/> from <paramref name="candidates"/> in rank order.
    ///
    /// <para>
    /// A shortfall is returned rather than thrown, and the caller refuses with the number in it. That
    /// matters: "3 short of 30 across 2 lots" tells a pharmacist whether to wait for a delivery or
    /// dispense what there is, and a bare "insufficient stock" does not. Handing back the partial
    /// shares as a success is the one thing this must not do — a line that quietly dispenses 27 of 30
    /// is a missed dose nobody was told about.
    /// </para>
    /// </summary>
    public static LotAllocationResult Allocate(IEnumerable<LotCandidate> candidates, decimal requestedQuantity)
    {
        if (requestedQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(requestedQuantity), "A dispense of nothing is not a dispense.");

        var shares = new List<LotShare>();
        var remaining = requestedQuantity;

        foreach (var candidate in candidates.Where(c => c.AvailableQuantity > 0).OrderBy(c => c.Rank))
        {
            if (remaining <= 0)
                break;

            var take = Math.Min(candidate.AvailableQuantity, remaining);

            shares.Add(new LotShare(candidate.StockLotId, take, candidate.Rank, candidate.LotNumber, candidate.ExpiryDate));
            remaining -= take;
        }

        return remaining > 0
            // The shares are kept on a shortfall so the refusal can say what it *could* have found,
            // but IsComplete is false and no caller may issue them.
            ? new LotAllocationResult(shares, remaining)
            : new LotAllocationResult(shares, 0m);
    }
}
