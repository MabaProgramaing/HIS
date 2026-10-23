using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.FacilityLayout;

/// <summary>
/// A labelled space on a floor plan: a room, a corridor, a stair. <see cref="Code"/> is unique in
/// the building (floor code + plan number, e.g. <c>F1-628</c>); <see cref="DrawingNumber"/> is the
/// number as printed, kept even when it repeats. The anchor is the label's position in metres -- where
/// the map puts its marker. A patient room or isolation room links to the ward room it became
/// (<see cref="EmrRoomId"/>), which is how the map shows its beds.
/// </summary>
public sealed class FacilitySpace : AuditableEntity
{
    public Guid FloorId { get; private set; }

    public string Code { get; private set; } = null!;

    public string? DrawingNumber { get; private set; }

    public string NameEn { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    public FacilitySpaceType Type { get; private set; }

    public decimal? AreaM2 { get; private set; }

    public decimal AnchorX { get; private set; }

    public decimal AnchorY { get; private set; }

    /// <summary>What the plan did not state and was assumed instead (an unlabelled bay, a repeated number).</summary>
    public string? SourceNote { get; private set; }

    public Guid? EmrRoomId { get; private set; }

    public bool IsActive { get; private set; }

    private FacilitySpace()
    {
    }

    public static FacilitySpace Create(
        Guid floorId,
        string code,
        string? drawingNumber,
        string nameEn,
        string nameAr,
        FacilitySpaceType type,
        decimal? areaM2,
        decimal anchorX,
        decimal anchorY,
        string? sourceNote = null)
    {
        if (floorId == Guid.Empty)
            throw new ArgumentException("Floor is required.", nameof(floorId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn) || string.IsNullOrWhiteSpace(nameAr))
            throw new ArgumentException("English and Arabic names are required.", nameof(nameEn));

        if (!Enum.IsDefined(type))
            throw new ArgumentException("Unknown space type.", nameof(type));

        if (areaM2 is <= 0)
            throw new ArgumentException("Area must be positive.", nameof(areaM2));

        return new FacilitySpace
        {
            FloorId = floorId,
            Code = code.Trim().ToUpperInvariant(),
            DrawingNumber = string.IsNullOrWhiteSpace(drawingNumber) ? null : drawingNumber.Trim(),
            NameEn = nameEn.Trim(),
            NameAr = nameAr.Trim(),
            Type = type,
            AreaM2 = areaM2,
            AnchorX = anchorX,
            AnchorY = anchorY,
            SourceNote = string.IsNullOrWhiteSpace(sourceNote) ? null : sourceNote.Trim(),
            IsActive = true,
        };
    }

    /// <summary>Only rooms a patient can be admitted to become ward rooms.</summary>
    public bool IsBedSpace => Type is FacilitySpaceType.PatientRoom or FacilitySpaceType.Isolation;

    public void LinkEmrRoom(Guid roomId)
    {
        if (roomId == Guid.Empty)
            throw new ArgumentException("Room is required.", nameof(roomId));

        if (!IsBedSpace)
            throw new InvalidOperationException("Only patient and isolation rooms are ward rooms.");

        EmrRoomId = roomId;
    }
}
