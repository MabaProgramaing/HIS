using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.FacilityLayout;

/// <summary>
/// One storey of a building. <see cref="Level"/> orders the stack (0 = ground, negative = basements);
/// elevation and height place it in 3D. The plan image covers <see cref="PlanWidthM"/> by
/// <see cref="PlanHeightM"/> metres from (<see cref="PlanOriginX"/>, <see cref="PlanOriginY"/>) in the
/// building's coordinates, and <see cref="WallsJson"/> holds the wall lines traced from the same
/// sheet as <c>[[x1,y1,x2,y2],...]</c> in metres.
/// </summary>
public sealed class FacilityFloor : AuditableEntity
{
    public Guid BuildingId { get; private set; }

    public string Code { get; private set; } = null!;

    public string NameEn { get; private set; } = null!;

    public string NameAr { get; private set; } = null!;

    public int Level { get; private set; }

    public decimal ElevationM { get; private set; }

    public decimal HeightM { get; private set; }

    public string? PlanFile { get; private set; }

    public decimal PlanOriginX { get; private set; }

    public decimal PlanOriginY { get; private set; }

    public decimal PlanWidthM { get; private set; }

    public decimal PlanHeightM { get; private set; }

    public string WallsJson { get; private set; } = "[]";

    public bool IsActive { get; private set; }

    private FacilityFloor()
    {
    }

    public static FacilityFloor Create(
        Guid buildingId, string code, string nameEn, string nameAr, int level, decimal elevationM, decimal heightM)
    {
        if (buildingId == Guid.Empty)
            throw new ArgumentException("Building is required.", nameof(buildingId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(nameEn) || string.IsNullOrWhiteSpace(nameAr))
            throw new ArgumentException("English and Arabic names are required.", nameof(nameEn));

        if (heightM <= 0)
            throw new ArgumentException("Floor height must be positive.", nameof(heightM));

        return new FacilityFloor
        {
            BuildingId = buildingId,
            Code = code.Trim().ToUpperInvariant(),
            NameEn = nameEn.Trim(),
            NameAr = nameAr.Trim(),
            Level = level,
            ElevationM = elevationM,
            HeightM = heightM,
            IsActive = true,
        };
    }

    public void SetPlan(string planFile, decimal originX, decimal originY, decimal widthM, decimal heightM, string wallsJson)
    {
        if (string.IsNullOrWhiteSpace(planFile))
            throw new ArgumentException("Plan file is required.", nameof(planFile));

        if (widthM <= 0 || heightM <= 0)
            throw new ArgumentException("Plan size must be positive.", nameof(widthM));

        PlanFile = planFile.Trim();
        PlanOriginX = originX;
        PlanOriginY = originY;
        PlanWidthM = widthM;
        PlanHeightM = heightM;
        WallsJson = string.IsNullOrWhiteSpace(wallsJson) ? "[]" : wallsJson;
    }
}
