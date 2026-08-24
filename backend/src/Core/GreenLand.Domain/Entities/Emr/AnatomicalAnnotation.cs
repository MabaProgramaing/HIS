using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The visual-annotation layer of the three-layer separation required by spec §16 — screen/SVG
/// coordinates only, freely replaceable without touching AnatomicalFinding clinical data.
/// Coordinates are normalized (0.0-1.0), not raw pixels, so the same annotation renders correctly
/// regardless of the viewer's screen/SVG size.
/// </summary>
public sealed class AnatomicalAnnotation : AuditableEntity
{
    public Guid AnatomicalFindingId { get; private set; }

    public BodyMapView BodyMapView { get; private set; }

    public decimal CoordinateX { get; private set; }

    public decimal CoordinateY { get; private set; }

    public string? RegionId { get; private set; }

    private AnatomicalAnnotation()
    {
    }

    public static AnatomicalAnnotation Create(
        Guid anatomicalFindingId, BodyMapView bodyMapView, decimal coordinateX, decimal coordinateY, string? regionId = null)
    {
        if (anatomicalFindingId == Guid.Empty)
            throw new ArgumentException("Anatomical finding is required.", nameof(anatomicalFindingId));

        if (coordinateX is < 0 or > 1)
            throw new ArgumentException("Coordinate X must be normalized between 0.0 and 1.0.", nameof(coordinateX));

        if (coordinateY is < 0 or > 1)
            throw new ArgumentException("Coordinate Y must be normalized between 0.0 and 1.0.", nameof(coordinateY));

        return new AnatomicalAnnotation
        {
            AnatomicalFindingId = anatomicalFindingId,
            BodyMapView = bodyMapView,
            CoordinateX = coordinateX,
            CoordinateY = coordinateY,
            RegionId = string.IsNullOrWhiteSpace(regionId) ? null : regionId.Trim(),
        };
    }
}
