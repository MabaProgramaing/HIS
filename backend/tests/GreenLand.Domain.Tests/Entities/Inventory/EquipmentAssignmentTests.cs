using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

/// <summary>
/// An assignment is a spell, not a current value — "where was the ultrasound in March" has to stay
/// answerable after an infection-control incident or a theft. So the tests here are about a closed
/// spell staying closed, and about refusing a row that would record nothing while occupying the one
/// open slot a unit has.
/// </summary>
public class EquipmentAssignmentTests
{
    private static readonly DateTimeOffset March = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private static EquipmentAssignment Open(Guid? orgUnitId = null) =>
        EquipmentAssignment.Open(
            Guid.NewGuid(), Guid.NewGuid(), March, orgUnitId ?? Guid.NewGuid(), reason: "  physio gym  ");

    [Fact]
    public void Open_StartsAnOpenSpellAndTrimsTheReason()
    {
        var unitId = Guid.NewGuid();
        var byUserId = Guid.NewGuid();
        var orgUnitId = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var custodianUserId = Guid.NewGuid();

        var assignment = EquipmentAssignment.Open(
            unitId, byUserId, March, orgUnitId, roomId, custodianUserId, "  physio gym  ");

        Assert.Equal(unitId, assignment.EquipmentUnitId);
        Assert.Equal(byUserId, assignment.AssignedByUserId);
        Assert.Equal(March, assignment.AssignedAt);
        Assert.Equal(orgUnitId, assignment.OrgUnitId);
        Assert.Equal(roomId, assignment.RoomId);
        Assert.Equal(custodianUserId, assignment.CustodianUserId);
        Assert.Equal("physio gym", assignment.Reason);
        Assert.True(assignment.IsOpen);
        Assert.Null(assignment.ReleasedAt);
    }

    [Fact]
    public void Open_AcceptsAnyOneOfDepartmentRoomOrCustodian()
    {
        // A wheelchair may be assigned to a custodian with no room; a fixed machine to a room with
        // no custodian. Only naming none of the three is meaningless.
        Assert.True(EquipmentAssignment.Open(Guid.NewGuid(), Guid.NewGuid(), March, orgUnitId: Guid.NewGuid()).IsOpen);
        Assert.True(EquipmentAssignment.Open(Guid.NewGuid(), Guid.NewGuid(), March, roomId: Guid.NewGuid()).IsOpen);
        Assert.True(
            EquipmentAssignment.Open(Guid.NewGuid(), Guid.NewGuid(), March, custodianUserId: Guid.NewGuid()).IsOpen);
    }

    [Fact]
    public void Open_RefusesAnAssignmentThatRecordsNothing()
    {
        // It would hold the unit's one open slot while saying nothing, blocking the next real
        // assignment for no benefit.
        Assert.Throws<ArgumentException>(() => EquipmentAssignment.Open(Guid.NewGuid(), Guid.NewGuid(), March));
    }

    [Fact]
    public void Open_RequiresTheUnitAndWhoAssignedIt()
    {
        Assert.Throws<ArgumentException>(
            () => EquipmentAssignment.Open(Guid.Empty, Guid.NewGuid(), March, orgUnitId: Guid.NewGuid()));
        Assert.Throws<ArgumentException>(
            () => EquipmentAssignment.Open(Guid.NewGuid(), Guid.Empty, March, orgUnitId: Guid.NewGuid()));
    }

    [Fact]
    public void Release_ClosesTheSpellAndRecordsWho()
    {
        var assignment = Open();
        var releasedByUserId = Guid.NewGuid();
        var april = March.AddMonths(1);

        assignment.Release(releasedByUserId, april, "  moved to ward 3  ");

        Assert.False(assignment.IsOpen);
        Assert.Equal(april, assignment.ReleasedAt);
        Assert.Equal(releasedByUserId, assignment.ReleasedByUserId);
        Assert.Equal("moved to ward 3", assignment.Reason);
    }

    [Fact]
    public void Release_IsIdempotentSoARetriedTransferDoesNotFail()
    {
        // A transfer closes one spell and opens the next. A caller retrying after a partial failure
        // should finish the job, not be told off for the half that already succeeded.
        var assignment = Open();
        var april = March.AddMonths(1);
        assignment.Release(Guid.NewGuid(), april);

        var laterUserId = Guid.NewGuid();
        assignment.Release(laterUserId, March.AddMonths(6), "later");

        // The first release stands: it is when the device actually moved.
        Assert.Equal(april, assignment.ReleasedAt);
        Assert.NotEqual(laterUserId, assignment.ReleasedByUserId);
    }

    [Fact]
    public void Release_RefusesToCloseBeforeItBegan()
    {
        Assert.Throws<ArgumentException>(() => Open().Release(Guid.NewGuid(), March.AddDays(-1)));
    }

    [Fact]
    public void Release_RequiresWhoReleasedIt()
    {
        Assert.Throws<ArgumentException>(() => Open().Release(Guid.Empty, March.AddMonths(1)));
    }

    [Fact]
    public void Release_KeepsTheOriginalReasonWhenGivenNone()
    {
        var assignment = Open();

        assignment.Release(Guid.NewGuid(), March.AddMonths(1));

        Assert.Equal("physio gym", assignment.Reason);
    }
}
