using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class LegalHoldTests
{
    private static readonly Guid EmployeeId = Guid.NewGuid();
    private static readonly Guid PlacedByUserId = Guid.NewGuid();
    private static readonly DateTimeOffset PlacedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_SetsFieldsAndIsActive()
    {
        var hold = LegalHold.Create(EmployeeId, " Pending litigation ", " CASE-123 ", PlacedByUserId, PlacedAt);

        Assert.Equal(EmployeeId, hold.EmployeeId);
        Assert.Equal("Pending litigation", hold.Reason);
        Assert.Equal("CASE-123", hold.CaseReference);
        Assert.Equal(PlacedByUserId, hold.PlacedByUserId);
        Assert.Equal(PlacedAt, hold.PlacedAt);
        Assert.True(hold.IsActive);
        Assert.Null(hold.LiftedAt);
        Assert.Null(hold.LiftedByUserId);
    }

    [Fact]
    public void Create_WithEmptyEmployeeId_Throws()
    {
        Assert.Throws<ArgumentException>(() => LegalHold.Create(Guid.Empty, "Reason", null, PlacedByUserId, PlacedAt));
    }

    [Fact]
    public void Create_WithBlankReason_Throws()
    {
        Assert.Throws<ArgumentException>(() => LegalHold.Create(EmployeeId, "   ", null, PlacedByUserId, PlacedAt));
    }

    [Fact]
    public void Create_WithNoCaseReference_LeavesItNull()
    {
        var hold = LegalHold.Create(EmployeeId, "Reason", null, PlacedByUserId, PlacedAt);

        Assert.Null(hold.CaseReference);
    }

    [Fact]
    public void Lift_SetsLiftedFieldsAndIsActiveFalse()
    {
        var hold = LegalHold.Create(EmployeeId, "Reason", null, PlacedByUserId, PlacedAt);
        var liftedByUserId = Guid.NewGuid();
        var liftedAt = PlacedAt.AddDays(30);

        hold.Lift(liftedByUserId, liftedAt);

        Assert.False(hold.IsActive);
        Assert.Equal(liftedByUserId, hold.LiftedByUserId);
        Assert.Equal(liftedAt, hold.LiftedAt);
    }

    [Fact]
    public void Lift_WhenAlreadyLifted_Throws()
    {
        var hold = LegalHold.Create(EmployeeId, "Reason", null, PlacedByUserId, PlacedAt);
        hold.Lift(Guid.NewGuid(), PlacedAt.AddDays(1));

        Assert.Throws<InvalidOperationException>(() => hold.Lift(Guid.NewGuid(), PlacedAt.AddDays(2)));
    }
}
