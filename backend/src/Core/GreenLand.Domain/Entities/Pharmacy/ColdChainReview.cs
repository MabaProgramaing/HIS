using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>What a pharmacist decided about stock that sat through a temperature excursion (spec §37).</summary>
public enum ColdChainDecision
{
    /// <summary>Nobody has judged it yet. The stock is not dispensable while a review sits here.</summary>
    Pending = 1,

    /// <summary>Within the manufacturer's stability limits: the stock goes back into use.</summary>
    Released = 2,

    /// <summary>Compromised: held out of use pending disposal or return.</summary>
    Quarantined = 3,

    /// <summary>Compromised beyond keeping: quarantined and marked for destruction.</summary>
    Destroyed = 4,
}

/// <summary>
/// A pharmacist's work item raised by an Inventory temperature excursion (spec §37).
///
/// Inventory notices the fridge; the pharmacy has to decide what it means for the medicines that were
/// in it, because that judgement is against the manufacturer's stability data for each product, not
/// against a threshold. Until it is made, the affected lots are not dispensable — that is the whole
/// point of the work item, and it is why the block lives on the review rather than on the excursion:
/// the excursion belongs to Inventory, and pharmacy must be able to hold its own stock without
/// reaching into someone else's aggregate.
///
/// The dispenses that already went out during the excursion are recorded with it, because the first
/// question a recall-style follow-up asks is "who received this while the fridge was warm".
/// </summary>
public sealed class ColdChainReview : AuditableEntity
{
    public Guid TemperatureExcursionId { get; private set; }

    public string ExcursionNumber { get; private set; } = null!;

    public Guid WarehouseId { get; private set; }

    public Guid? LocationId { get; private set; }

    public DateTimeOffset ExcursionStartedAt { get; private set; }

    public DateTimeOffset? ExcursionEndedAt { get; private set; }

    public decimal PeakTemperatureCelsius { get; private set; }

    public decimal? MinAllowedCelsius { get; private set; }

    public decimal? MaxAllowedCelsius { get; private set; }

    public ColdChainDecision Decision { get; private set; } = ColdChainDecision.Pending;

    public Guid? DecidedByUserId { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>
    /// Genuinely narrative: a stability assessment cites the manufacturer's guidance for the product
    /// and the measured excursion. There is no enumeration that could carry that honestly.
    /// </summary>
    public string? DecisionNotes { get; private set; }

    /// <summary>How many dispenses of the affected lots went out between the excursion's start and its detection.</summary>
    public int DispensesDuringExcursion { get; private set; }

    public bool IsPending => Decision is ColdChainDecision.Pending;

    /// <summary>A lot stays out of use unless a pharmacist released it.</summary>
    public bool BlocksDispensing => Decision is not ColdChainDecision.Released;

    private readonly List<ColdChainReviewLot> _lots = [];

    public IReadOnlyCollection<ColdChainReviewLot> Lots => _lots.AsReadOnly();

    private ColdChainReview()
    {
    }

    public static ColdChainReview Raise(
        Guid temperatureExcursionId,
        string excursionNumber,
        Guid warehouseId,
        Guid? locationId,
        DateTimeOffset excursionStartedAt,
        DateTimeOffset? excursionEndedAt,
        decimal peakTemperatureCelsius,
        decimal? minAllowedCelsius,
        decimal? maxAllowedCelsius)
    {
        if (temperatureExcursionId == Guid.Empty)
            throw new ArgumentException("An excursion is required.", nameof(temperatureExcursionId));

        if (string.IsNullOrWhiteSpace(excursionNumber))
            throw new ArgumentException("The excursion number is required.", nameof(excursionNumber));

        return new ColdChainReview
        {
            TemperatureExcursionId = temperatureExcursionId,
            ExcursionNumber = excursionNumber.Trim(),
            WarehouseId = warehouseId,
            LocationId = locationId,
            ExcursionStartedAt = excursionStartedAt,
            ExcursionEndedAt = excursionEndedAt,
            PeakTemperatureCelsius = peakTemperatureCelsius,
            MinAllowedCelsius = minAllowedCelsius,
            MaxAllowedCelsius = maxAllowedCelsius,
            Decision = ColdChainDecision.Pending,
        };
    }

    public ColdChainReviewLot AddLot(
        Guid stockLotId,
        Guid inventoryItemId,
        Guid? medicationProductId,
        Guid? medicationConceptId,
        string? lotNumber,
        DateOnly? expiryDate,
        decimal quantityAtRisk,
        int dispensesDuringExcursion)
    {
        if (_lots.Any(l => l.StockLotId == stockLotId))
            throw new InvalidOperationException("That lot is already on this review.");

        var lot = ColdChainReviewLot.Create(
            stockLotId, inventoryItemId, medicationProductId, medicationConceptId,
            lotNumber, expiryDate, quantityAtRisk, dispensesDuringExcursion);

        _lots.Add(lot);
        DispensesDuringExcursion += dispensesDuringExcursion;

        return lot;
    }

    /// <summary>
    /// The pharmacist's judgement. A decision other than <see cref="ColdChainDecision.Pending"/> is
    /// final here: changing one's mind about stability is a new assessment, not an edit of the old.
    /// </summary>
    public void Decide(ColdChainDecision decision, Guid decidedByUserId, DateTimeOffset decidedAt, string? notes)
    {
        if (!IsPending)
            throw new InvalidOperationException($"This review was already {Decision.ToString().ToLowerInvariant()}.");

        if (decision is ColdChainDecision.Pending)
            throw new ArgumentException("A decision has to decide something.", nameof(decision));

        if (!Enum.IsDefined(decision))
            throw new ArgumentException("Unknown cold-chain decision.", nameof(decision));

        if (decidedByUserId == Guid.Empty)
            throw new ArgumentException("A decision must be recorded by a signed-in user.", nameof(decidedByUserId));

        if (decision is not ColdChainDecision.Released && string.IsNullOrWhiteSpace(notes))
            throw new ArgumentException("Withdrawing stock from use needs the assessment that justifies it.", nameof(notes));

        Decision = decision;
        DecidedByUserId = decidedByUserId;
        DecidedAt = decidedAt;
        DecisionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    /// <summary>Links the Inventory quarantine movement a compromised decision produced, per lot.</summary>
    public void AttachQuarantine(Guid stockLotId, Guid transactionId)
    {
        var lot = _lots.FirstOrDefault(l => l.StockLotId == stockLotId)
                  ?? throw new InvalidOperationException("That lot is not on this review.");

        lot.AttachQuarantine(transactionId);
    }
}

/// <summary>One lot that was in the affected location while the temperature was out of range.</summary>
public sealed class ColdChainReviewLot : AuditableEntity
{
    public Guid ColdChainReviewId { get; private set; }

    public Guid StockLotId { get; private set; }

    public Guid InventoryItemId { get; private set; }

    /// <summary>The pharmacy's product for the item, where one exists — a fridge also holds non-medication stock.</summary>
    public Guid? MedicationProductId { get; private set; }

    public Guid? MedicationConceptId { get; private set; }

    public string? LotNumber { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    /// <summary>What was on hand in the affected location when the excursion was detected.</summary>
    public decimal QuantityAtRisk { get; private set; }

    /// <summary>How many dispense lines of this lot went out between the excursion's start and now.</summary>
    public int DispensesDuringExcursion { get; private set; }

    public Guid? QuarantineTransactionId { get; private set; }

    private ColdChainReviewLot()
    {
    }

    internal static ColdChainReviewLot Create(
        Guid stockLotId,
        Guid inventoryItemId,
        Guid? medicationProductId,
        Guid? medicationConceptId,
        string? lotNumber,
        DateOnly? expiryDate,
        decimal quantityAtRisk,
        int dispensesDuringExcursion)
    {
        if (stockLotId == Guid.Empty)
            throw new ArgumentException("A lot is required.", nameof(stockLotId));

        return new ColdChainReviewLot
        {
            StockLotId = stockLotId,
            InventoryItemId = inventoryItemId,
            MedicationProductId = medicationProductId,
            MedicationConceptId = medicationConceptId,
            LotNumber = string.IsNullOrWhiteSpace(lotNumber) ? null : lotNumber.Trim(),
            ExpiryDate = expiryDate,
            QuantityAtRisk = quantityAtRisk,
            DispensesDuringExcursion = dispensesDuringExcursion,
        };
    }

    internal void AttachQuarantine(Guid transactionId) => QuarantineTransactionId = transactionId;
}
