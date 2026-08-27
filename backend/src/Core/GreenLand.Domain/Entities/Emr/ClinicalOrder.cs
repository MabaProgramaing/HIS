using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The generic CPOE shell (spec §33) -- one shape for every order type, since patient/encounter/
/// provider/priority/dates/indication/instructions/status/cancellation are identical across order
/// types. Type-specific detail lives in LaboratoryResult/ImagingStudy/PathologyReport, each
/// referencing back via ClinicalOrderId.
/// </summary>
public sealed class ClinicalOrder : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public OrderType OrderType { get; private set; }

    public OrderPriority Priority { get; private set; }

    public Guid OrderingProviderId { get; private set; }

    public DateTimeOffset OrderedAt { get; private set; }

    public DateTimeOffset? RequestedAt { get; private set; }

    public string ClinicalIndication { get; private set; } = null!;

    public string? Instructions { get; private set; }

    public OrderStatus Status { get; private set; }

    public string? CancellationReason { get; private set; }

    /// <summary>Coded cancellation/discontinuation reason (policy §16); <see cref="CancellationReason"/> keeps the text snapshot.</summary>
    public Guid? CancellationReasonItemId { get; private set; }

    public Guid? RelatedDiagnosisId { get; private set; }

    /// <summary>Authoritative orderable reference for lab orders (policy §12); at most one of the three definition ids is set, matching <see cref="OrderType"/>.</summary>
    public Guid? LabTestDefinitionId { get; private set; }

    public Guid? RadiologyStudyDefinitionId { get; private set; }

    public Guid? ProcedureDefinitionId { get; private set; }

    /// <summary>Display snapshot of the orderable item's name at ordering time (policy §7). Legacy rows predate the catalog and have neither id nor snapshot.</summary>
    public string? OrderableName { get; private set; }

    private ClinicalOrder()
    {
    }

    public static ClinicalOrder Create(
        Guid patientId,
        Guid encounterId,
        OrderType orderType,
        OrderPriority priority,
        Guid orderingProviderId,
        string clinicalIndication,
        DateTimeOffset orderedAt,
        DateTimeOffset? requestedAt = null,
        string? instructions = null,
        Guid? relatedDiagnosisId = null,
        Guid? labTestDefinitionId = null,
        Guid? radiologyStudyDefinitionId = null,
        Guid? procedureDefinitionId = null,
        string? orderableName = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("Encounter is required.", nameof(encounterId));

        if (orderingProviderId == Guid.Empty)
            throw new ArgumentException("Ordering provider is required.", nameof(orderingProviderId));

        if (string.IsNullOrWhiteSpace(clinicalIndication))
            throw new ArgumentException("Clinical indication is required.", nameof(clinicalIndication));

        var order = new ClinicalOrder
        {
            PatientId = patientId,
            EncounterId = encounterId,
            OrderType = orderType,
            Priority = priority,
            OrderingProviderId = orderingProviderId,
            ClinicalIndication = clinicalIndication.Trim(),
            OrderedAt = orderedAt,
            RequestedAt = requestedAt,
            Instructions = string.IsNullOrWhiteSpace(instructions) ? null : instructions.Trim(),
            Status = OrderStatus.Placed,
            RelatedDiagnosisId = relatedDiagnosisId,
            LabTestDefinitionId = labTestDefinitionId,
            RadiologyStudyDefinitionId = radiologyStudyDefinitionId,
            ProcedureDefinitionId = procedureDefinitionId,
            OrderableName = string.IsNullOrWhiteSpace(orderableName) ? null : orderableName.Trim(),
        };

        order.AddDomainEvent(new ClinicalOrderPlacedDomainEvent(order.Id, order.PatientId, order.EncounterId, order.OrderType));

        return order;
    }

    public void Accept() => TransitionTo(OrderStatus.Accepted, OrderStatus.Placed);

    public void Schedule() => TransitionTo(OrderStatus.Scheduled, OrderStatus.Accepted, OrderStatus.Placed);

    public void StartProgress() => TransitionTo(OrderStatus.InProgress, OrderStatus.Scheduled, OrderStatus.Accepted, OrderStatus.Placed);

    public void Complete() => TransitionTo(OrderStatus.Completed, OrderStatus.InProgress);

    public void MarkResulted() => TransitionTo(OrderStatus.Resulted, OrderStatus.Completed);

    public void Cancel(string reason, Guid? reasonItemId = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A cancellation reason is required.", nameof(reason));

        if (Status is OrderStatus.Completed or OrderStatus.Resulted or OrderStatus.Cancelled or OrderStatus.Discontinued)
            throw new InvalidOperationException($"An order in status '{Status}' cannot be cancelled.");

        SetStatus(OrderStatus.Cancelled);
        CancellationReason = reason.Trim();
        CancellationReasonItemId = reasonItemId;
    }

    public void Discontinue(string reason, Guid? reasonItemId = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A discontinuation reason is required.", nameof(reason));

        if (Status is OrderStatus.Cancelled or OrderStatus.Discontinued)
            throw new InvalidOperationException($"An order in status '{Status}' cannot be discontinued.");

        SetStatus(OrderStatus.Discontinued);
        CancellationReason = reason.Trim();
        CancellationReasonItemId = reasonItemId;
    }

    private void TransitionTo(OrderStatus target, params OrderStatus[] allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
            throw new InvalidOperationException($"Cannot move an order from status '{Status}' to '{target}'.");

        SetStatus(target);
    }

    private void SetStatus(OrderStatus status)
    {
        var previousStatus = Status;
        Status = status;

        AddDomainEvent(new ClinicalOrderStatusChangedDomainEvent(Id, PatientId, previousStatus, status));
    }
}
