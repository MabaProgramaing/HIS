using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// One orderable inside an order set, with the defaults it carries into the basket. The clinician
/// still reviews and can deselect it before anything is placed (spec §23) -- a set is a starting
/// point, never a blind submission.
/// </summary>
public sealed class OrderSetItem : AuditableEntity
{
    public Guid OrderSetId { get; private set; }

    public OrderType OrderType { get; private set; }

    /// <summary>Catalog reference for the orderable (policy §12); <see cref="OrderableName"/> keeps the text snapshot.</summary>
    public Guid? LabTestDefinitionId { get; private set; }

    public Guid? RadiologyStudyDefinitionId { get; private set; }

    public Guid? ProcedureDefinitionId { get; private set; }

    public string OrderableName { get; private set; } = null!;

    public OrderPriority DefaultPriority { get; private set; }

    public string? DefaultInstructions { get; private set; }

    /// <summary>Whether the item arrives ticked in the basket; optional extras arrive unticked.</summary>
    public bool SelectedByDefault { get; private set; }

    public int DisplayOrder { get; private set; }

    private OrderSetItem()
    {
    }

    public static OrderSetItem Create(
        Guid orderSetId,
        OrderType orderType,
        string orderableName,
        OrderPriority defaultPriority,
        int displayOrder,
        Guid? labTestDefinitionId,
        Guid? radiologyStudyDefinitionId,
        Guid? procedureDefinitionId = null,
        string? defaultInstructions = null,
        bool selectedByDefault = true)
    {
        if (string.IsNullOrWhiteSpace(orderableName))
            throw new ArgumentException("Orderable name is required.", nameof(orderableName));

        return new OrderSetItem
        {
            OrderSetId = orderSetId,
            OrderType = orderType,
            OrderableName = orderableName.Trim(),
            DefaultPriority = defaultPriority,
            DisplayOrder = displayOrder,
            LabTestDefinitionId = labTestDefinitionId,
            RadiologyStudyDefinitionId = radiologyStudyDefinitionId,
            ProcedureDefinitionId = procedureDefinitionId,
            DefaultInstructions = string.IsNullOrWhiteSpace(defaultInstructions) ? null : defaultInstructions.Trim(),
            SelectedByDefault = selectedByDefault,
        };
    }
}
