using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.FacilityLayout;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.FacilityLayout;

public sealed record FacilityBedDto(Guid Id, string Code, string Status);

public sealed record FacilityWardRefDto(Guid Id, string Code, string NameEn, string? NameAr);

public sealed record FacilitySpaceDto(
    Guid Id,
    string FloorCode,
    string Code,
    string? DrawingNumber,
    string NameEn,
    string NameAr,
    string Type,
    decimal? AreaM2,
    decimal AnchorX,
    decimal AnchorY,
    string? SourceNote,
    Guid? RoomId,
    FacilityWardRefDto? Ward,
    IReadOnlyList<FacilityBedDto> Beds);

public sealed record FacilityFloorDto(
    Guid Id,
    string Code,
    string NameEn,
    string NameAr,
    int Level,
    decimal ElevationM,
    decimal HeightM,
    bool HasPlan,
    decimal PlanOriginX,
    decimal PlanOriginY,
    decimal PlanWidthM,
    decimal PlanHeightM,
    // [x1, y1, x2, y2] in metres, building coordinates.
    IReadOnlyList<double[]> Walls);

public sealed record FacilityLayoutDto(
    Guid Id,
    string Code,
    string NameEn,
    string NameAr,
    string? Source,
    IReadOnlyList<FacilityFloorDto> Floors,
    IReadOnlyList<FacilitySpaceDto> Spaces);

/// <summary>
/// A building with its floors and every labelled space, for the 3D map any module can show
/// (facility:map:read). For the spaces that are ward rooms it adds the beds and their current status
/// -- but only to a caller who may see ward occupancy (emr:adt:read); everyone else gets the rooms
/// without beds. Bed status only, never who is in a bed. The first active building when no code is given.
/// </summary>
public sealed record GetFacilityLayoutQuery(string? BuildingCode = null)
    : IQuery<Result<FacilityLayoutDto>>, IRequirePermission
{
    public string PermissionCode => "facility:map:read";
}

public sealed class GetFacilityLayoutQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetFacilityLayoutQuery, Result<FacilityLayoutDto>>
{
    public async Task<Result<FacilityLayoutDto>> Handle(GetFacilityLayoutQuery request, CancellationToken cancellationToken)
    {
        var code = request.BuildingCode?.Trim().ToUpperInvariant();
        var building = await dbContext.FacilityBuildings.AsNoTracking()
            .Where(b => b.IsActive && (code == null || b.Code == code))
            .OrderBy(b => b.Code)
            .FirstOrDefaultAsync(cancellationToken);

        if (building is null)
            return Result.Failure<FacilityLayoutDto>(Error.NotFound("Facility.BuildingNotFound", "No building layout has been loaded."));

        var floors = await dbContext.FacilityFloors.AsNoTracking()
            .Where(f => f.BuildingId == building.Id && f.IsActive)
            .OrderBy(f => f.Level)
            .ToListAsync(cancellationToken);

        var floorIds = floors.Select(f => f.Id).ToList();
        var floorCodes = floors.ToDictionary(f => f.Id, f => f.Code);

        var spaces = await dbContext.FacilitySpaces.AsNoTracking()
            .Where(s => floorIds.Contains(s.FloorId) && s.IsActive)
            .OrderBy(s => s.Code)
            .ToListAsync(cancellationToken);

        var showsWards = currentUser.HasPermission("emr:adt:read");
        var roomIds = showsWards
            ? spaces.Where(s => s.EmrRoomId != null).Select(s => s.EmrRoomId!.Value).ToList()
            : [];
        var rooms = await (
                from room in dbContext.Rooms.AsNoTracking()
                where roomIds.Contains(room.Id)
                join ward in dbContext.Wards.AsNoTracking() on room.WardId equals ward.Id
                select new { room.Id, Ward = new FacilityWardRefDto(ward.Id, ward.Code, ward.NameEn, ward.NameAr) })
            .ToDictionaryAsync(r => r.Id, r => r.Ward, cancellationToken);

        var beds = (await dbContext.Beds.AsNoTracking()
                .Where(b => roomIds.Contains(b.RoomId) && b.IsActive)
                .Select(b => new { b.RoomId, b.Id, b.Code, b.Status })
                .ToListAsync(cancellationToken))
            .GroupBy(b => b.RoomId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<FacilityBedDto>)group
                    .OrderBy(b => b.Code)
                    .Select(b => new FacilityBedDto(b.Id, b.Code, b.Status.ToString()))
                    .ToList());

        var floorDtos = floors
            .Select(f => new FacilityFloorDto(
                f.Id, f.Code, f.NameEn, f.NameAr, f.Level, f.ElevationM, f.HeightM, f.PlanFile != null,
                f.PlanOriginX, f.PlanOriginY, f.PlanWidthM, f.PlanHeightM,
                JsonSerializer.Deserialize<List<double[]>>(f.WallsJson) ?? []))
            .ToList();

        var spaceDtos = spaces
            .Select(s => new FacilitySpaceDto(
                s.Id, floorCodes[s.FloorId], s.Code, s.DrawingNumber, s.NameEn, s.NameAr, s.Type.ToString(), s.AreaM2,
                s.AnchorX, s.AnchorY, s.SourceNote, showsWards ? s.EmrRoomId : null,
                s.EmrRoomId is { } roomId && rooms.TryGetValue(roomId, out var ward) ? ward : null,
                s.EmrRoomId is { } bedRoomId && beds.TryGetValue(bedRoomId, out var roomBeds) ? roomBeds : []))
            .ToList();

        return Result.Success(new FacilityLayoutDto(
            building.Id, building.Code, building.NameEn, building.NameAr, building.Source, floorDtos, spaceDtos));
    }
}

public sealed record FacilityFloorPlanDto(string BuildingCode, string PlanFile);

/// <summary>Which plan image a floor uses. The controller serves the file; this only says which one, and to whom.</summary>
public sealed record GetFacilityFloorPlanQuery(Guid FloorId) : IQuery<Result<FacilityFloorPlanDto>>, IRequirePermission
{
    public string PermissionCode => "facility:map:read";
}

public sealed class GetFacilityFloorPlanQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetFacilityFloorPlanQuery, Result<FacilityFloorPlanDto>>
{
    public async Task<Result<FacilityFloorPlanDto>> Handle(GetFacilityFloorPlanQuery request, CancellationToken cancellationToken)
    {
        var plan = await (
                from floor in dbContext.FacilityFloors.AsNoTracking()
                where floor.Id == request.FloorId && floor.IsActive && floor.PlanFile != null
                join building in dbContext.FacilityBuildings.AsNoTracking() on floor.BuildingId equals building.Id
                select new FacilityFloorPlanDto(building.Code, floor.PlanFile!))
            .FirstOrDefaultAsync(cancellationToken);

        return plan is null
            ? Result.Failure<FacilityFloorPlanDto>(Error.NotFound("Facility.FloorPlanNotFound", "This floor has no plan image."))
            : Result.Success(plan);
    }
}
