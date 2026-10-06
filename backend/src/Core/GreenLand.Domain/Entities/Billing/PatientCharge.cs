using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

public enum PatientChargeStatus
{
    /// <summary>Recorded, not yet on an invoice.</summary>
    Pending,

    /// <summary>On a sales invoice; the invoice now carries the money.</summary>
    Invoiced,

    /// <summary>Withdrawn before invoicing (charged in error, waived).</summary>
    Voided,
}

/// <summary>
/// Something a patient owes for, captured where care happens -- a visit's consultation fee, a procedure
/// -- and waiting to be invoiced. Charges are what links billing to visits and appointments: each carries
/// the visit (and appointment) it was for, and, once invoiced, the invoice it went onto. Prices are
/// snapshotted at capture, so a later price-list change does not rewrite what was charged.
/// </summary>
public sealed class PatientCharge : AuditableEntity
{
    public const int MaxDescriptionLength = 300;
    public const int MaxReasonLength = 300;

    public Guid PatientId { get; private set; }

    public Guid? EncounterId { get; private set; }

    public Guid? AppointmentId { get; private set; }

    /// <summary>The lab, imaging or procedure order this charge was captured from.</summary>
    public Guid? ClinicalOrderId { get; private set; }

    public Guid BillableServiceId { get; private set; }

    public BillableServiceCategory Category { get; private set; }

    public string Description { get; private set; } = null!;

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public decimal Amount => decimal.Round(Quantity * UnitPrice, 2);

    public PatientChargeStatus Status { get; private set; }

    /// <summary>
    /// What makes an automatic charge unique (e.g. one consultation fee per visit), so capturing it twice
    /// -- a retried request, a replayed event -- cannot charge twice. Null for charges added by hand.
    /// </summary>
    public string? SourceKey { get; private set; }

    public DateTimeOffset ChargedAt { get; private set; }

    public Guid? SalesInvoiceId { get; private set; }

    /// <summary>Coded reason ("reason-charge-void" catalog); <see cref="VoidReason"/> keeps the text snapshot.</summary>
    public Guid? VoidReasonItemId { get; private set; }

    public string? VoidReason { get; private set; }

    public DateTimeOffset? VoidedAt { get; private set; }

    private PatientCharge()
    {
    }

    public static PatientCharge Capture(
        Guid patientId,
        BillableService service,
        decimal quantity,
        DateTimeOffset chargedAt,
        Guid? encounterId = null,
        Guid? appointmentId = null,
        string? sourceKey = null,
        Guid? clinicalOrderId = null)
    {
        ArgumentNullException.ThrowIfNull(service);

        if (patientId == Guid.Empty)
            throw new ArgumentException("A patient is required.", nameof(patientId));

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "The quantity must be positive.");

        if (!service.IsActive)
            throw new InvalidOperationException($"Service '{service.Code}' is not active.");

        return new PatientCharge
        {
            PatientId = patientId,
            EncounterId = encounterId,
            AppointmentId = appointmentId,
            ClinicalOrderId = clinicalOrderId,
            BillableServiceId = service.Id,
            Category = service.Category,
            Description = service.NameEn.Length > MaxDescriptionLength ? service.NameEn[..MaxDescriptionLength] : service.NameEn,
            Quantity = quantity,
            UnitPrice = service.Price,
            Status = PatientChargeStatus.Pending,
            SourceKey = string.IsNullOrWhiteSpace(sourceKey) ? null : sourceKey.Trim(),
            ChargedAt = chargedAt,
        };
    }

    /// <summary>The visit came from an appointment: the charge carries both.</summary>
    public void LinkAppointment(Guid appointmentId)
    {
        if (appointmentId == Guid.Empty)
            throw new ArgumentException("The appointment is required.", nameof(appointmentId));

        AppointmentId = appointmentId;
    }

    public void MarkInvoiced(Guid salesInvoiceId)
    {
        if (Status != PatientChargeStatus.Pending)
            throw new InvalidOperationException($"Only a pending charge can be invoiced; this one is {Status}.");

        Status = PatientChargeStatus.Invoiced;
        SalesInvoiceId = salesInvoiceId;
    }

    /// <summary>The invoice it was on was cancelled or voided: the charge is owed again.</summary>
    public void ReleaseFromInvoice()
    {
        if (Status != PatientChargeStatus.Invoiced)
            throw new InvalidOperationException($"Only an invoiced charge can be released; this one is {Status}.");

        Status = PatientChargeStatus.Pending;
        SalesInvoiceId = null;
    }

    public void Void(Guid reasonItemId, string reason, DateTimeOffset at)
    {
        if (Status != PatientChargeStatus.Pending)
            throw new InvalidOperationException($"Only a pending charge can be voided; this one is {Status}. Cancel or void its invoice instead.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required.", nameof(reason));

        var text = reason.Trim();
        Status = PatientChargeStatus.Voided;
        VoidReasonItemId = reasonItemId;
        VoidReason = text.Length > MaxReasonLength ? text[..MaxReasonLength] : text;
        VoidedAt = at;
    }
}
