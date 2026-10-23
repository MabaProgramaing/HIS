using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.FacilityLayout;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Persistence.Seed;

/// <summary>
/// The Greenland hospital's building as its architect drew it (MOH-P01-24, sheets A.02-A.08): seven
/// floors, every labelled space with its number, name, use and area, the wall lines the 3D map
/// extrudes -- and, from the two inpatient floors, the wards, rooms and beds admissions use. The data
/// is traced from the plans by <c>tools/facility/build_greenland_layout.py</c>; what the plans did not
/// state (an unlabelled bay, a repeated number) is carried on the space as its source note.
///
/// Runs in every environment: it is the hospital's own structure, not demonstration data. Additive
/// and idempotent per code -- a building, floor, space, ward, room or bed that already exists is
/// never changed, so a ward renamed or a bed taken out of service by the hospital stays that way, and
/// once a space is linked to its ward room the link is left alone.
/// </summary>
public static class FacilityLayoutSeeder
{
    private const string DatasetFile = "greenland-hospital-layout.json.gz";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static async Task SeedAsync(ApplicationDbContext dbContext, CancellationToken cancellationToken = default)
    {
        var layout = ReadLayout();

        var building = await dbContext.FacilityBuildings
            .FirstOrDefaultAsync(b => b.Code == layout.Building.Code, cancellationToken);

        if (building is null)
        {
            building = FacilityBuilding.Create(layout.Building.Code, layout.Building.NameEn, layout.Building.NameAr, layout.Source);
            dbContext.FacilityBuildings.Add(building);
        }

        var floors = await dbContext.FacilityFloors
            .Where(f => f.BuildingId == building.Id)
            .ToDictionaryAsync(f => f.Code, cancellationToken);

        foreach (var row in layout.Floors)
        {
            if (floors.ContainsKey(row.Code))
                continue;

            var floor = FacilityFloor.Create(building.Id, row.Code, row.NameEn, row.NameAr, row.Level, row.ElevationM, row.HeightM);
            floor.SetPlan(row.Plan.File, row.Plan.OriginX, row.Plan.OriginY, row.Plan.WidthM, row.Plan.HeightM,
                JsonSerializer.Serialize(row.Walls));
            dbContext.FacilityFloors.Add(floor);
            floors[row.Code] = floor;
        }

        var floorIds = floors.Values.Select(f => f.Id).ToList();
        var spaces = await dbContext.FacilitySpaces
            .Where(s => floorIds.Contains(s.FloorId))
            .ToDictionaryAsync(s => s.Code, cancellationToken);

        foreach (var row in layout.Spaces)
        {
            if (spaces.ContainsKey(row.Code))
                continue;

            var space = FacilitySpace.Create(
                floors[row.Floor].Id, row.Code, row.DrawingNumber, row.NameEn, row.NameAr,
                Enum.Parse<FacilitySpaceType>(row.Type), row.AreaM2, row.AnchorX, row.AnchorY, row.Note);
            dbContext.FacilitySpaces.Add(space);
            spaces[row.Code] = space;
        }

        await SeedWardsAsync(dbContext, layout, spaces, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedWardsAsync(
        ApplicationDbContext dbContext,
        LayoutRow layout,
        IReadOnlyDictionary<string, FacilitySpace> spaces,
        CancellationToken cancellationToken)
    {
        var wardCodes = layout.Wards.Select(w => w.Code).ToList();
        var wards = await dbContext.Wards
            .Where(w => wardCodes.Contains(w.Code))
            .ToDictionaryAsync(w => w.Code, cancellationToken);

        foreach (var row in layout.Wards)
        {
            if (wards.ContainsKey(row.Code))
                continue;

            var ward = Ward.Create(row.Code, row.NameEn, row.NameAr);
            dbContext.Wards.Add(ward);
            wards[row.Code] = ward;
        }

        var wardIds = wards.Values.Select(w => w.Id).ToList();
        var rooms = await dbContext.Rooms
            .Where(r => wardIds.Contains(r.WardId))
            .ToListAsync(cancellationToken);
        var roomIds = rooms.Select(r => r.Id).ToList();
        var beds = await dbContext.Beds
            .Where(b => roomIds.Contains(b.RoomId))
            .ToListAsync(cancellationToken);

        foreach (var row in layout.Spaces.Where(s => s.Beds > 0))
        {
            var space = spaces[row.Code];
            if (space.EmrRoomId is not null)
                continue;

            var wardRow = layout.Wards.Single(w => w.Floor == row.Floor);
            var ward = wards[wardRow.Code];

            var room = rooms.FirstOrDefault(r => r.WardId == ward.Id && r.Code == space.Code);
            if (room is null)
            {
                room = Room.Create(ward.Id, space.Code, $"{space.NameEn} {space.DrawingNumber}".Trim());
                dbContext.Rooms.Add(room);
                rooms.Add(room);
            }

            for (var index = 0; index < row.Beds; index++)
            {
                var bedCode = ((char)('A' + index)).ToString();
                if (beds.Any(b => b.RoomId == room.Id && b.Code == bedCode))
                    continue;

                var bed = Bed.Create(room.Id, bedCode);
                dbContext.Beds.Add(bed);
                beds.Add(bed);
            }

            space.LinkEmrRoom(room.Id);
        }
    }

    private static LayoutRow ReadLayout()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(name => name.EndsWith(DatasetFile, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"The bundled dataset '{DatasetFile}' is missing from the assembly.");

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);

        return JsonSerializer.Deserialize<LayoutRow>(gzip, JsonOptions)
            ?? throw new InvalidOperationException($"The bundled dataset '{DatasetFile}' is empty.");
    }

    private sealed record LayoutRow(
        string Source,
        BuildingRow Building,
        IReadOnlyList<WardRow> Wards,
        IReadOnlyList<FloorRow> Floors,
        IReadOnlyList<SpaceRow> Spaces);

    private sealed record BuildingRow(string Code, string NameEn, string NameAr);

    private sealed record WardRow(string Code, string Floor, string NameEn, string NameAr);

    private sealed record PlanRow(string File, decimal OriginX, decimal OriginY, decimal WidthM, decimal HeightM);

    private sealed record FloorRow(
        string Code,
        int Level,
        string NameEn,
        string NameAr,
        decimal ElevationM,
        decimal HeightM,
        PlanRow Plan,
        IReadOnlyList<decimal[]> Walls);

    private sealed record SpaceRow(
        string Floor,
        string Code,
        string? DrawingNumber,
        string NameEn,
        string NameAr,
        string Type,
        decimal? AreaM2,
        decimal AnchorX,
        decimal AnchorY,
        int Beds,
        string? Note);
}
