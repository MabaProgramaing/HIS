using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// An orderable a clinician has pinned for themselves (spec §21). Personal, not shared: it changes
/// what one user reaches for first and never what anyone else sees.
/// </summary>
public sealed class ClinicianOrderFavourite : AuditableEntity
{
    public Guid ClinicianId { get; private set; }

    public OrderType OrderType { get; private set; }

    public Guid? LabTestDefinitionId { get; private set; }

    public Guid? RadiologyStudyDefinitionId { get; private set; }

    public Guid? ProcedureDefinitionId { get; private set; }

    public string OrderableName { get; private set; } = null!;

    public OrderPriority DefaultPriority { get; private set; }

    public string? DefaultInstructions { get; private set; }

    private ClinicianOrderFavourite()
    {
    }

    public static ClinicianOrderFavourite Create(
        Guid clinicianId,
        OrderType orderType,
        string orderableName,
        OrderPriority defaultPriority,
        Guid? labTestDefinitionId = null,
        Guid? radiologyStudyDefinitionId = null,
        Guid? procedureDefinitionId = null,
        string? defaultInstructions = null)
    {
        if (clinicianId == Guid.Empty)
            throw new ArgumentException("Clinician is required.", nameof(clinicianId));

        if (string.IsNullOrWhiteSpace(orderableName))
            throw new ArgumentException("Orderable name is required.", nameof(orderableName));

        return new ClinicianOrderFavourite
        {
            ClinicianId = clinicianId,
            OrderType = orderType,
            OrderableName = orderableName.Trim(),
            DefaultPriority = defaultPriority,
            LabTestDefinitionId = labTestDefinitionId,
            RadiologyStudyDefinitionId = radiologyStudyDefinitionId,
            ProcedureDefinitionId = procedureDefinitionId,
            DefaultInstructions = string.IsNullOrWhiteSpace(defaultInstructions) ? null : defaultInstructions.Trim(),
        };
    }
}
