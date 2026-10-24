using GreenLand.Application.Features.FacilityLayout;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.FacilityLayout;
using GreenLand.Persistence.Seed;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.FacilityLayout;

public class FacilityLayoutSeederTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task FreshDatabase_GetsTheBuilding_AndTheWardsRoomsAndBedsDrawnOnIt()
    {
        await FacilityLayoutSeeder.SeedAsync(_fixture.DbContext);
        _fixture.DbContext.ChangeTracker.Clear();
        var db = _fixture.DbContext;

        var building = Assert.Single(await db.FacilityBuildings.ToListAsync());
        Assert.Equal("GLH", building.Code);
        Assert.Equal(["B1", "B2", "B3", "F1", "F2", "F3", "GF"], (await db.FacilityFloors.Select(f => f.Code).ToListAsync()).Order());
        Assert.Equal(232, await db.FacilitySpaces.CountAsync());

        // Two inpatient floors: 8 ward rooms (17 beds) on the first, 7 (15 beds) on the second, where
        // the bottom-left bay is the adult recreation room instead.
        var wards = await db.Wards.Where(w => w.Code.StartsWith("IPD-")).ToListAsync();
        Assert.Equal(["IPD-F1", "IPD-F2"], wards.Select(w => w.Code).Order());
        Assert.All(wards, w => Assert.False(string.IsNullOrWhiteSpace(w.NameAr)));

        var bedsByWard = await (
                from bed in db.Beds
                join room in db.Rooms on bed.RoomId equals room.Id
                join ward in db.Wards on room.WardId equals ward.Id
                group bed by ward.Code into g
                select new { Ward = g.Key, Beds = g.Count() })
            .ToDictionaryAsync(x => x.Ward, x => x.Beds);
        Assert.Equal(17, bedsByWard["IPD-F1"]);
        Assert.Equal(15, bedsByWard["IPD-F2"]);

        var room638 = await db.Rooms.SingleAsync(r => r.Code == "F1-638");
        Assert.Equal(["A", "B", "C"], await db.Beds.Where(b => b.RoomId == room638.Id).Select(b => b.Code).OrderBy(c => c).ToListAsync());

        // Every ward room is linked from its space, and only patient and isolation rooms are.
        var linked = await db.FacilitySpaces.Where(s => s.EmrRoomId != null).ToListAsync();
        Assert.Equal(15, linked.Count);
        Assert.All(linked, s => Assert.True(s.IsBedSpace));
        Assert.Equal(2, linked.Count(s => s.Type == FacilitySpaceType.Isolation));

        // What the plans did not state travels with the space.
        Assert.NotNull((await db.FacilitySpaces.SingleAsync(s => s.Code == "F1-636")).SourceNote);
    }

    [Fact]
    public async Task Rerun_AddsNothing_AndKeepsTheHospitalsChanges()
    {
        await FacilityLayoutSeeder.SeedAsync(_fixture.DbContext);
        var bed = await _fixture.DbContext.Beds.FirstAsync();
        bed.MarkOutOfService();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await FacilityLayoutSeeder.SeedAsync(_fixture.DbContext);
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(232, await _fixture.DbContext.FacilitySpaces.CountAsync());
        Assert.Equal(15, await _fixture.DbContext.Rooms.CountAsync());
        Assert.Equal(32, await _fixture.DbContext.Beds.CountAsync());
        Assert.Equal(BedStatus.OutOfService, (await _fixture.DbContext.Beds.SingleAsync(b => b.Id == bed.Id)).Status);
    }

    [Fact]
    public async Task ExistingWardWithTheSameCode_IsReused()
    {
        _fixture.DbContext.Wards.Add(Ward.Create("IPD-F1", "Rehab Ward One", "جناح التأهيل الأول"));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        await FacilityLayoutSeeder.SeedAsync(_fixture.DbContext);
        _fixture.DbContext.ChangeTracker.Clear();

        var ward = await _fixture.DbContext.Wards.SingleAsync(w => w.Code == "IPD-F1");
        Assert.Equal("Rehab Ward One", ward.NameEn);
        Assert.Equal(8, await _fixture.DbContext.Rooms.CountAsync(r => r.WardId == ward.Id));
    }

    [Fact]
    public async Task Layout_ShowsBedStatus_ButNoPatient()
    {
        await FacilityLayoutSeeder.SeedAsync(_fixture.DbContext);
        var room = await _fixture.DbContext.Rooms.SingleAsync(r => r.Code == "F2-634");
        var bed = await _fixture.DbContext.Beds.SingleAsync(b => b.RoomId == room.Id);
        bed.Occupy();
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new GetFacilityLayoutQueryHandler(_fixture.DbContext, new FakeCurrentUserService())
            .Handle(new GetFacilityLayoutQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Value.Floors.Count);
        Assert.Equal(-3, result.Value.Floors[0].Level);
        Assert.All(result.Value.Floors, f => Assert.NotEmpty(f.Walls));
        var isolation = result.Value.Spaces.Single(s => s.Code == "F2-634");
        Assert.Equal("IPD-F2", isolation.Ward!.Code);
        Assert.Equal("Occupied", Assert.Single(isolation.Beds).Status);
        Assert.Empty(result.Value.Spaces.Single(s => s.Code == "B1-317").Beds);
    }

    [Fact]
    public async Task Layout_WithoutWardAccess_ShowsRoomsButNoBeds()
    {
        await FacilityLayoutSeeder.SeedAsync(_fixture.DbContext);
        _fixture.DbContext.ChangeTracker.Clear();
        var mapOnly = new FakeCurrentUserService { GrantedPermissions = ["facility:map:read"] };

        var result = await new GetFacilityLayoutQueryHandler(_fixture.DbContext, mapOnly)
            .Handle(new GetFacilityLayoutQuery(), CancellationToken.None);

        Assert.Equal(232, result.Value.Spaces.Count);
        Assert.All(result.Value.Spaces, s =>
        {
            Assert.Empty(s.Beds);
            Assert.Null(s.Ward);
            Assert.Null(s.RoomId);
        });
    }

    [Fact]
    public async Task NoLayoutLoaded_IsNotFound()
    {
        var result = await new GetFacilityLayoutQueryHandler(_fixture.DbContext, new FakeCurrentUserService())
            .Handle(new GetFacilityLayoutQuery(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Facility.BuildingNotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task FloorPlan_NamesTheBuildingFolderAndFile()
    {
        await FacilityLayoutSeeder.SeedAsync(_fixture.DbContext);
        var floor = await _fixture.DbContext.FacilityFloors.SingleAsync(f => f.Code == "GF");

        var result = await new GetFacilityFloorPlanQueryHandler(_fixture.DbContext)
            .Handle(new GetFacilityFloorPlanQuery(floor.Id), CancellationToken.None);

        Assert.Equal(new FacilityFloorPlanDto("GLH", "GF.webp"), result.Value);
    }

    public void Dispose() => _fixture.Dispose();
}
