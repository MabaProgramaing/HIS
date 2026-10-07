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
    public const int MaxApprovalNumberLength = 60;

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

    // --- insurance split (set when the charge is invoiced) ---------------------------------------

    /// <summary>The policy the charge was split under; null for a self-pay charge.</summary>
    public Guid? PatientInsuranceId { get; private set; }

    public Guid? InsurancePayerId { get; private set; }

    /// <summary>What the payer owes; claimed through an <see cref="InsuranceClaimBatch"/>.</summary>
    public decimal InsurerShare { get; private set; }

    /// <summary>What the patient owes and is invoiced for.</summary>
    public decimal PatientShare => Amount - InsurerShare;

    /// <summary>The part of the visit co-pay this charge carried (moved from the payer to the patient).</summary>
    public decimal CopayAmount { get; private set; }

    /// <summary>The payer's prior-approval number, for categories the plan covers only with approval.</summary>
    public string? ApprovalNumber { get; private set; }

    /// <summary>The claim batch the insurer share is claimed in.</summary>
    public Guid? ClaimBatchId { get; private set; }

    /// <summary>What the payer refused of <see cref="InsurerShare"/>, recorded when the claim is settled.</summary>
    public decimal ClaimRejectedAmount { get; private set; }

    /// <summary>Coded reason ("reason-claim-rejection" catalog); <see cref="ClaimRejectionReason"/> keeps the text.</summary>
    public Guid? ClaimRejectionReasonItemId { get; private set; }

    public string? ClaimRejectionReason { get; private set; }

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

    /// <summary>
    /// Billed: the patient share went onto <paramref name="salesInvoiceId"/> (null when the payer covers it
    /// all) and the insurer share, if any, waits to be claimed.
    /// </summary>
    public void MarkInvoiced(Guid? salesInvoiceId, InsuranceSplit? split = null)
    {
        if (Status != PatientChargeStatus.Pending)
            throw new InvalidOperationException($"Only a pending charge can be invoiced; this one is {Status}.");

        if (split is not null)
        {
            if (split.InsurerShare < 0 || split.InsurerShare > Amount || split.CopayAmount < 0)
                throw new ArgumentOutOfRangeException(nameof(split), "The insurer share must be between zero and the charge amount.");

            PatientInsuranceId = split.PatientInsuranceId;
            InsurancePayerId = split.PayerId;
            InsurerShare = split.InsurerShare;
            CopayAmount = split.CopayAmount;
        }

        if (salesInvoiceId is null && PatientShare > 0)
            throw new InvalidOperationException("A charge with a patient share must go onto the patient's invoice.");

        Status = PatientChargeStatus.Invoiced;
        SalesInvoiceId = salesInvoiceId;
    }

    /// <summary>The invoice it was on was cancelled or voided: the charge is owed again, and is split afresh when re-invoiced.</summary>
    public void ReleaseFromInvoice()
    {
        if (Status != PatientChargeStatus.Invoiced)
            throw new InvalidOperationException($"Only an invoiced charge can be released; this one is {Status}.");

        if (ClaimBatchId is not null)
            throw new InvalidOperationException($"'{Description}' is already claimed from the insurer; take it out of the claim first.");

        Status = PatientChargeStatus.Pending;
        SalesInvoiceId = null;
        PatientInsuranceId = null;
        InsurancePayerId = null;
        InsurerShare = 0;
        CopayAmount = 0;
    }

    /// <summary>Records (or clears) the payer's prior-approval number before the charge is invoiced.</summary>
    public void SetApprovalNumber(string? approvalNumber)
    {
        if (Status != PatientChargeStatus.Pending)
            throw new InvalidOperationException($"The approval can only be changed before the charge is invoiced; this one is {Status}.");

        var text = approvalNumber?.Trim();
        if (text is { Length: > MaxApprovalNumberLength })
            throw new ArgumentException($"At most {MaxApprovalNumberLength} characters.", nameof(approvalNumber));

        ApprovalNumber = string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>The insurer share is claimed in <paramref name="batchId"/>.</summary>
    public void AddToClaim(Guid batchId)
    {
        if (Status != PatientChargeStatus.Invoiced || InsurerShare <= 0)
            throw new InvalidOperationException($"'{Description}' has no insurer share to claim.");

        if (ClaimBatchId is not null)
            throw new InvalidOperationException($"'{Description}' is already claimed.");

        ClaimBatchId = batchId;
    }

    /// <summary>Taken out of a draft claim (e.g. papers missing); it can go into a later one.</summary>
    public void RemoveFromClaim()
    {
        ClaimBatchId = null;
        ClaimRejectedAmount = 0;
        ClaimRejectionReasonItemId = null;
        ClaimRejectionReason = null;
    }

    /// <summary>The payer refused <paramref name="amount"/> of the insurer share.</summary>
    public void RejectClaim(decimal amount, Guid reasonItemId, string reason)
    {
        if (ClaimBatchId is null)
            throw new InvalidOperationException($"'{Description}' is not claimed.");

        if (amount <= 0 || amount > InsurerShare)
            throw new ArgumentOutOfRangeException(nameof(amount), $"The rejected amount for '{Description}' must be between zero and its insurer share ({InsurerShare:0.00}).");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required.", nameof(reason));

        var text = reason.Trim();
        ClaimRejectedAmount = decimal.Round(amount, 2);
        ClaimRejectionReasonItemId = reasonItemId;
        ClaimRejectionReason = text.Length > MaxReasonLength ? text[..MaxReasonLength] : text;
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

/// <summary>How one charge splits between the patient and the payer of <paramref name="PatientInsuranceId"/>.</summary>
public sealed record InsuranceSplit(Guid PatientInsuranceId, Guid PayerId, decimal InsurerShare, decimal CopayAmount);
