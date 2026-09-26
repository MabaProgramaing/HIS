using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>RFQ lifecycle (spec §6.3 / Appendix A).</summary>
public enum RfqStatus
{
    Draft = 1,
    Sent = 2,
    Closed = 3,
    Awarded = 4,
    Cancelled = 5,
}

/// <summary>How an invited supplier has responded to the RFQ (spec §6.3, §26.2).</summary>
public enum RfqInvitationResponse
{
    Invited = 1,
    Responded = 2,
    Declined = 3,
    NoResponse = 4,
}

/// <summary>
/// A request for quotation (spec §6.3). Built from approved requisition lines or standalone, sent to
/// a set of invited suppliers, and answered by <see cref="SupplierQuotation"/> documents. Post-send
/// changes bump <see cref="Version"/> rather than silently editing what suppliers were sent, so a
/// quotation stays bound to the exact version it answered (spec §6.3 / §34).
/// </summary>
public sealed class RequestForQuotation : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid? SourceRequisitionId { get; private set; }

    public RfqStatus Status { get; private set; }

    /// <summary>Incremented by every post-send amendment; a quotation records the version it answered.</summary>
    public int Version { get; private set; }

    public DateOnly? ResponseDueDate { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    private readonly List<RfqLine> _lines = [];

    public IReadOnlyCollection<RfqLine> Lines => _lines.AsReadOnly();

    private readonly List<RfqSupplierInvitation> _invitations = [];

    public IReadOnlyCollection<RfqSupplierInvitation> Invitations => _invitations.AsReadOnly();

    private RequestForQuotation()
    {
    }

    public static RequestForQuotation Create(
        Func<Guid, string> numberFactory, Guid? sourceRequisitionId, DateOnly? responseDueDate, string? notes)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        var rfq = new RequestForQuotation
        {
            SourceRequisitionId = sourceRequisitionId,
            Status = RfqStatus.Draft,
            Version = 1,
            ResponseDueDate = responseDueDate,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        var number = numberFactory(rfq.Id);
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("RFQ number is required.", nameof(numberFactory));
        rfq.Number = number.Trim();

        return rfq;
    }

    public void AddLine(Guid itemId, decimal quantity, Guid uomId, string? specNotes, Guid? sourceRequisitionLineId)
    {
        EnsureDraft();
        _lines.Add(RfqLine.Create(itemId, quantity, uomId, specNotes, sourceRequisitionLineId));
    }

    public void RemoveLine(Guid lineId)
    {
        EnsureDraft();
        _lines.RemoveAll(l => l.Id == lineId);
    }

    public void InviteSupplier(Guid supplierId)
    {
        if (Status is RfqStatus.Awarded or RfqStatus.Cancelled)
            throw new InvalidOperationException($"Cannot invite suppliers to a {Status} RFQ.");

        if (_invitations.Any(i => i.SupplierId == supplierId))
            return;

        _invitations.Add(RfqSupplierInvitation.Create(supplierId));
    }

    public void Send()
    {
        EnsureDraft();
        if (_lines.Count == 0)
            throw new InvalidOperationException("Cannot send an RFQ with no lines.");
        if (_invitations.Count == 0)
            throw new InvalidOperationException("Cannot send an RFQ with no invited suppliers.");

        Status = RfqStatus.Sent;
        SentAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Records a post-send change as a new version (spec §6.3). Quotations already captured stay
    /// bound to the version they answered, so a buyer can see which quotes are against stale terms.
    /// </summary>
    public void Amend(DateOnly? responseDueDate, string? notes)
    {
        if (Status != RfqStatus.Sent)
            throw new InvalidOperationException($"Only a sent RFQ can be amended; this one is {Status}.");

        Version++;
        ResponseDueDate = responseDueDate ?? ResponseDueDate;
        Notes = string.IsNullOrWhiteSpace(notes) ? Notes : notes.Trim();
    }

    public void RecordInvitationResponse(Guid supplierId, RfqInvitationResponse response)
    {
        var invitation = _invitations.FirstOrDefault(i => i.SupplierId == supplierId)
            ?? throw new InvalidOperationException($"Supplier '{supplierId}' was not invited to this RFQ.");

        invitation.RecordResponse(response);
    }

    public void Close()
    {
        if (Status != RfqStatus.Sent)
            throw new InvalidOperationException($"Only a sent RFQ can be closed; this one is {Status}.");

        Status = RfqStatus.Closed;
        foreach (var invitation in _invitations.Where(i => i.Response == RfqInvitationResponse.Invited))
            invitation.RecordResponse(RfqInvitationResponse.NoResponse);
    }

    public void MarkAwarded()
    {
        if (Status is not (RfqStatus.Sent or RfqStatus.Closed))
            throw new InvalidOperationException($"Cannot award a {Status} RFQ.");

        Status = RfqStatus.Awarded;
    }

    public void Cancel()
    {
        if (Status is RfqStatus.Awarded or RfqStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel a {Status} RFQ.");

        Status = RfqStatus.Cancelled;
    }

    private void EnsureDraft()
    {
        if (Status != RfqStatus.Draft)
            throw new InvalidOperationException($"The RFQ is {Status}; only a draft can be edited.");
    }
}

/// <summary>One requested item on an RFQ (spec §6.3).</summary>
public sealed class RfqLine : AuditableEntity
{
    public Guid RequestForQuotationId { get; private set; }

    public Guid ItemId { get; private set; }

    public decimal Quantity { get; private set; }

    public Guid UomId { get; private set; }

    public string? SpecNotes { get; private set; }

    public Guid? SourceRequisitionLineId { get; private set; }

    private RfqLine()
    {
    }

    internal static RfqLine Create(Guid itemId, decimal quantity, Guid uomId, string? specNotes, Guid? sourceRequisitionLineId)
    {
        if (itemId == Guid.Empty)
            throw new ArgumentException("Item is required.", nameof(itemId));

        if (uomId == Guid.Empty)
            throw new ArgumentException("Unit of measure is required.", nameof(uomId));

        if (quantity <= 0)
            throw new ArgumentException("Quantity must be positive.", nameof(quantity));

        return new RfqLine
        {
            ItemId = itemId,
            Quantity = quantity,
            UomId = uomId,
            SpecNotes = string.IsNullOrWhiteSpace(specNotes) ? null : specNotes.Trim(),
            SourceRequisitionLineId = sourceRequisitionLineId,
        };
    }
}

/// <summary>A supplier invited to quote, and how they responded (spec §6.3, §26.2).</summary>
public sealed class RfqSupplierInvitation : AuditableEntity
{
    public Guid RequestForQuotationId { get; private set; }

    public Guid SupplierId { get; private set; }

    public RfqInvitationResponse Response { get; private set; }

    public DateTimeOffset? RespondedAt { get; private set; }

    private RfqSupplierInvitation()
    {
    }

    internal static RfqSupplierInvitation Create(Guid supplierId)
    {
        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        return new RfqSupplierInvitation { SupplierId = supplierId, Response = RfqInvitationResponse.Invited };
    }

    internal void RecordResponse(RfqInvitationResponse response)
    {
        Response = response;
        RespondedAt = DateTimeOffset.UtcNow;
    }
}
