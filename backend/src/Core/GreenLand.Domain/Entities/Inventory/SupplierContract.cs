using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>
/// A negotiated price agreement with a supplier (spec §27.2). The header carries the commercial
/// terms; <see cref="SupplierContractLine"/> carries the per-item prices and volume breaks.
///
/// Two rules from §27.3 shape this aggregate:
///
/// - An expired contract stays readable but is never treated as active. Nothing here deletes; the
///   effective window decides what applies today, and <see cref="IsActiveOn"/> is the single place
///   that judgement is made.
/// - A price change is a new effective-dated line, never an overwrite. Amending closes the current
///   line and opens its successor, so a purchase order raised last month can still explain the price
///   it was raised at.
/// </summary>
public sealed class SupplierContract : AuditableEntity
{
    private readonly List<SupplierContractLine> _lines = [];

    public string ContractNumber { get; private set; } = null!;

    public Guid SupplierId { get; private set; }

    public string CurrencyCode { get; private set; } = null!;

    public DateOnly EffectiveFrom { get; private set; }

    /// <summary>Null for an open-ended contract. Set means it stops applying after that date.</summary>
    public DateOnly? EffectiveTo { get; private set; }

    public SupplierContractStatus Status { get; private set; }

    public string? PaymentTerms { get; private set; }

    public string? DeliveryTerms { get; private set; }

    /// <summary>
    /// Facility or region the contract covers (spec §27.2). Null means it applies everywhere -- a
    /// group-wide agreement rather than one negotiated for a single hospital.
    /// </summary>
    public Guid? FacilityWarehouseId { get; private set; }

    public string? Notes { get; private set; }

    public string? TerminationReason { get; private set; }

    public IReadOnlyCollection<SupplierContractLine> Lines => _lines.AsReadOnly();

    private SupplierContract()
    {
    }

    public static SupplierContract Create(
        string contractNumber,
        Guid supplierId,
        string currencyCode,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo = null,
        string? paymentTerms = null,
        string? deliveryTerms = null,
        Guid? facilityWarehouseId = null,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(contractNumber))
            throw new ArgumentException("Contract number is required.", nameof(contractNumber));

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency is required.", nameof(currencyCode));

        if (effectiveTo is { } to && to < effectiveFrom)
            throw new ArgumentException("The contract ends before it starts.", nameof(effectiveTo));

        return new SupplierContract
        {
            ContractNumber = contractNumber.Trim(),
            SupplierId = supplierId,
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            Status = SupplierContractStatus.Draft,
            PaymentTerms = Clean(paymentTerms),
            DeliveryTerms = Clean(deliveryTerms),
            FacilityWarehouseId = facilityWarehouseId,
            Notes = Clean(notes),
        };
    }

    /// <summary>Brings the contract into force. Only a draft can be activated.</summary>
    public void Activate()
    {
        if (Status != SupplierContractStatus.Draft)
            throw new InvalidOperationException("Only a draft contract can be activated.");

        if (_lines.Count == 0)
            throw new InvalidOperationException("A contract with no priced items cannot be activated.");

        Status = SupplierContractStatus.Active;
        AddDomainEvent(new SupplierContractActivatedDomainEvent(Id, ContractNumber, SupplierId, EffectiveFrom, EffectiveTo));
    }

    /// <summary>
    /// Ends the contract early, with a reason. Deliberately not a delete: §27.3 requires an ended
    /// contract to remain historically accessible.
    /// </summary>
    public void Terminate(string reason)
    {
        if (Status != SupplierContractStatus.Active)
            throw new InvalidOperationException("Only an active contract can be terminated.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A termination reason is required.", nameof(reason));

        Status = SupplierContractStatus.Terminated;
        TerminationReason = reason.Trim();
    }

    /// <summary>
    /// Whether the contract may be priced against on a given date. Both conditions matter: a
    /// terminated contract is never active, and neither is one whose window has passed even if
    /// nobody has got round to terminating it.
    /// </summary>
    public bool IsActiveOn(DateOnly date) =>
        Status == SupplierContractStatus.Active
        && date >= EffectiveFrom
        && (EffectiveTo is null || date <= EffectiveTo.Value);

    public SupplierContractLine AddLine(
        Guid itemId,
        decimal contractPrice,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo = null,
        decimal? minimumOrderQuantity = null,
        Guid? substituteItemId = null)
    {
        if (Status == SupplierContractStatus.Terminated)
            throw new InvalidOperationException("A terminated contract cannot be repriced.");

        var line = SupplierContractLine.Create(
            Id, itemId, contractPrice, effectiveFrom, effectiveTo, minimumOrderQuantity, substituteItemId);

        _lines.Add(line);
        return line;
    }

    /// <summary>
    /// Reprices an item by closing the current line the day before the new price starts and opening
    /// a successor (spec §27.3: "contract changes require effective dating/versioning rather than
    /// retroactive overwrite"). The old line keeps its price forever, so history stays explicable.
    /// </summary>
    public SupplierContractLine Reprice(Guid itemId, decimal newPrice, DateOnly effectiveFrom)
    {
        if (Status == SupplierContractStatus.Terminated)
            throw new InvalidOperationException("A terminated contract cannot be repriced.");

        var current = LineFor(itemId, effectiveFrom)
            ?? throw new InvalidOperationException("This contract has no line in force for that item on that date.");

        if (effectiveFrom <= current.EffectiveFrom)
            throw new ArgumentException(
                "A new price must start after the one it replaces; back-dating over an existing price would rewrite history.",
                nameof(effectiveFrom));

        current.CloseOn(effectiveFrom.AddDays(-1));

        return AddLine(
            itemId, newPrice, effectiveFrom,
            minimumOrderQuantity: current.MinimumOrderQuantity,
            substituteItemId: current.SubstituteItemId);
    }

    /// <summary>The line in force for an item on a date, or null when the contract does not price it then.</summary>
    public SupplierContractLine? LineFor(Guid itemId, DateOnly date) =>
        _lines.FirstOrDefault(l => l.ItemId == itemId && l.IsInForceOn(date));

    /// <summary>
    /// The price this contract would charge for a quantity on a date, honouring volume breaks
    /// (spec §27.2). Null when the contract does not apply -- either because it is not active or
    /// because it does not price the item.
    /// </summary>
    public decimal? PriceFor(Guid itemId, decimal quantity, DateOnly date)
    {
        if (!IsActiveOn(date))
            return null;

        return LineFor(itemId, date)?.PriceForQuantity(quantity);
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
