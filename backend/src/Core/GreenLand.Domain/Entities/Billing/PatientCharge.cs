using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

public enum PatientChargeStatus
{
    /// <summary>Captured from a clinical source and not yet on an invoice.</summary>
    Open = 1,

    /// <summary>Billed on a sales invoice (<see cref="PatientCharge.SalesInvoiceId"/>).</summary>
    Invoiced = 2,

    /// <summary>Withdrawn before it was invoiced -- the dispense was reversed or fully returned.</summary>
    Reversed = 3,
}

/// <summary>
/// One billable thing a patient received, captured from the clinical module that handed it over -- today a
/// dispensed medication line (spec §41). It holds what was given and to whom, never a price: pricing is
/// Billing's job and happens when the charges are invoiced, from the price list the cashier picks.
///
/// <para>The source pair (<see cref="SourceType"/>, <see cref="SourceId"/>) is unique, so a source that is
/// delivered twice can only ever produce one charge. A later return or reversal arrives as a quantity to take
/// off: before invoicing it simply shrinks the charge; after invoicing the invoice is already issued, so it is
/// recorded as <see cref="CreditDueQuantity"/> for someone to credit rather than altered silently.</para>
/// </summary>
public sealed class PatientCharge : AuditableEntity
{
    public const string PharmacyDispenseLineSource = "PharmacyDispenseLine";

    public string SourceType { get; private set; } = null!;

    public Guid SourceId { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    /// <summary>The Inventory item that was handed over; also the item the price list prices.</summary>
    public Guid ItemId { get; private set; }

    /// <summary>What the clinical source first reported.</summary>
    public decimal OriginalQuantity { get; private set; }

    /// <summary>What is chargeable now: the original less anything withdrawn before invoicing. For an invoiced
    /// charge it is what the invoice billed.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>Quantity returned or reversed after the charge was invoiced -- the part of the invoice that needs a credit.</summary>
    public decimal CreditDueQuantity { get; private set; }

    /// <summary>Quantity already credited on a customer credit note after invoicing -- a return that has been dealt with.</summary>
    public decimal CreditedQuantity { get; private set; }

    /// <summary>The most recent credit note raised for this charge's returns; null until one is.</summary>
    public Guid? CreditNoteId { get; private set; }

    public DateTimeOffset ChargedAt { get; private set; }

    public PatientChargeStatus Status { get; private set; }

    public Guid? SalesInvoiceId { get; private set; }

    public DateTimeOffset? InvoicedAt { get; private set; }

    public DateTimeOffset? ReversedAt { get; private set; }

    private PatientCharge()
    {
    }

    public static PatientCharge Create(
        string sourceType, Guid sourceId, Guid patientId, Guid encounterId, Guid itemId, decimal quantity, DateTimeOffset chargedAt)
    {
        if (string.IsNullOrWhiteSpace(sourceType))
            throw new ArgumentException("The charge source type is required.", nameof(sourceType));

        if (new[] { sourceId, patientId, encounterId, itemId }.Contains(Guid.Empty))
            throw new ArgumentException("The source, patient, encounter and item are all required.", nameof(sourceId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "A charge quantity must be greater than zero.");

        return new PatientCharge
        {
            SourceType = sourceType.Trim(),
            SourceId = sourceId,
            PatientId = patientId,
            EncounterId = encounterId,
            ItemId = itemId,
            OriginalQuantity = quantity,
            Quantity = quantity,
            ChargedAt = chargedAt,
            Status = PatientChargeStatus.Open,
        };
    }

    public void MarkInvoiced(Guid salesInvoiceId, DateTimeOffset at)
    {
        if (salesInvoiceId == Guid.Empty)
            throw new ArgumentException("The invoice is required.", nameof(salesInvoiceId));

        if (Status != PatientChargeStatus.Open)
            throw new InvalidOperationException($"Only an open charge can be invoiced; this one is {Status}.");

        SalesInvoiceId = salesInvoiceId;
        InvoicedAt = at;
        Status = PatientChargeStatus.Invoiced;
    }

    /// <summary>
    /// A return or reversal of <paramref name="quantity"/> reached the clinical source. Open: the charge shrinks (and is
    /// withdrawn when nothing is left). Invoiced: the invoice stands and the quantity is recorded as credit due.
    /// Already reversed: nothing to do. Returns whether anything changed.
    /// </summary>
    public bool ApplyReversal(decimal quantity, DateTimeOffset at)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "A reversed quantity must be greater than zero.");

        switch (Status)
        {
            case PatientChargeStatus.Open:
                Quantity = Math.Max(0m, Quantity - quantity);

                if (Quantity == 0m)
                {
                    Status = PatientChargeStatus.Reversed;
                    ReversedAt = at;
                }

                return true;

            case PatientChargeStatus.Invoiced:
                CreditDueQuantity = Math.Min(Quantity - CreditedQuantity, CreditDueQuantity + quantity);
                return true;

            default:
                return false;
        }
    }

    /// <summary>Moves <paramref name="quantity"/> of the returned-after-invoicing quantity from "credit due" to "credited",
    /// because a credit note for it is being issued. Called before the note is saved so both persist together.</summary>
    public void ApplyCredit(decimal quantity)
    {
        if (Status != PatientChargeStatus.Invoiced)
            throw new InvalidOperationException($"Only an invoiced charge can be credited; this one is {Status}.");

        if (quantity <= 0 || quantity > CreditDueQuantity)
            throw new ArgumentOutOfRangeException(nameof(quantity), $"Quantity must be between 0 and the {CreditDueQuantity} credit due.");

        CreditDueQuantity -= quantity;
        CreditedQuantity += quantity;
    }

    /// <summary>Puts back what <see cref="ApplyCredit"/> moved, when the credit note could not be issued.</summary>
    public void UndoCredit(decimal quantity)
    {
        CreditedQuantity = Math.Max(0m, CreditedQuantity - quantity);
        CreditDueQuantity += quantity;
    }

    public void RecordCreditNote(Guid creditNoteId)
    {
        if (creditNoteId == Guid.Empty)
            throw new ArgumentException("The credit note is required.", nameof(creditNoteId));

        CreditNoteId = creditNoteId;
    }

    /// <summary>
    /// The invoice that billed this charge was cancelled or voided, so it is open again -- minus anything already
    /// returned, which no longer needs crediting because the invoice that carried it is gone.
    /// </summary>
    public void ReleaseFromInvoice(DateTimeOffset at)
    {
        if (Status != PatientChargeStatus.Invoiced)
            throw new InvalidOperationException($"Only an invoiced charge can be released; this one is {Status}.");

        Quantity = Math.Max(0m, Quantity - CreditDueQuantity - CreditedQuantity);
        CreditDueQuantity = 0m;
        CreditedQuantity = 0m;
        CreditNoteId = null;
        SalesInvoiceId = null;
        InvoicedAt = null;

        if (Quantity == 0m)
        {
            Status = PatientChargeStatus.Reversed;
            ReversedAt = at;
        }
        else
        {
            Status = PatientChargeStatus.Open;
        }
    }
}

/// <summary>
/// How patient charges are invoiced when the cashier does not say (one row, like the other policies): the price list
/// they are priced from. With none configured, invoicing must be given a price list each time.
/// </summary>
public sealed class PatientChargePolicy : AuditableEntity
{
    public Guid? DefaultPriceListId { get; private set; }

    /// <summary>The tax code applied to every invoiced charge line when invoicing names none; null bills them untaxed.</summary>
    public Guid? DefaultTaxCodeId { get; private set; }

    private PatientChargePolicy()
    {
    }

    public static PatientChargePolicy Create(Guid? defaultPriceListId, Guid? defaultTaxCodeId = null)
    {
        var policy = new PatientChargePolicy();
        policy.Configure(defaultPriceListId, defaultTaxCodeId);
        return policy;
    }

    public void Configure(Guid? defaultPriceListId, Guid? defaultTaxCodeId = null)
    {
        if (defaultPriceListId == Guid.Empty)
            throw new ArgumentException("Price list cannot be an empty id.", nameof(defaultPriceListId));

        if (defaultTaxCodeId == Guid.Empty)
            throw new ArgumentException("Tax code cannot be an empty id.", nameof(defaultTaxCodeId));

        DefaultPriceListId = defaultPriceListId;
        DefaultTaxCodeId = defaultTaxCodeId;
    }
}
