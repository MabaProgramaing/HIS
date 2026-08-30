using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class StockReservationTests
{
    private static readonly Guid ItemId = Guid.NewGuid();
    private static readonly Guid WarehouseId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 8, 28, 12, 0, 0, TimeSpan.Zero);

    private static StockReservation CreateReservation(
        decimal quantity = 10m,
        ReservationStrength strength = ReservationStrength.Hard,
        DateTimeOffset? expiresAt = null) =>
        StockReservation.Create(
            id => $"RSV-{id}", ItemId, WarehouseId, quantity, ReservationType.Procedure, strength, expiresAt: expiresAt);

    [Fact]
    public void Create_StartsActiveWithNothingConsumed()
    {
        var reservation = CreateReservation();

        Assert.Equal(ReservationStatus.Active, reservation.Status);
        Assert.Equal(10m, reservation.RemainingQuantity);
        Assert.Equal(0m, reservation.ConsumedQuantity);
    }

    [Fact]
    public void Create_NonPositiveQuantity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateReservation(quantity: 0m));
    }

    [Fact]
    public void HoldsStock_IsTrueOnlyForHardReservations()
    {
        Assert.True(CreateReservation(strength: ReservationStrength.Hard).HoldsStock);
        Assert.False(CreateReservation(strength: ReservationStrength.Soft).HoldsStock);
    }

    [Fact]
    public void Consume_PartialAmount_KeepsTheReservationActive()
    {
        var reservation = CreateReservation();

        reservation.Consume(4m, Now);

        Assert.Equal(ReservationStatus.Active, reservation.Status);
        Assert.Equal(6m, reservation.RemainingQuantity);
    }

    [Fact]
    public void Consume_EntireQuantity_ClosesTheReservation()
    {
        var reservation = CreateReservation();

        reservation.Consume(10m, Now);

        Assert.Equal(ReservationStatus.Consumed, reservation.Status);
        Assert.Equal(Now, reservation.ClosedAt);
    }

    [Fact]
    public void Consume_MoreThanRemains_Throws()
    {
        var reservation = CreateReservation();
        reservation.Consume(7m, Now);

        Assert.Throws<InvalidOperationException>(() => reservation.Consume(4m, Now));
    }

    [Fact]
    public void Consume_AfterRelease_Throws()
    {
        var reservation = CreateReservation();
        reservation.Release(Now);

        Assert.Throws<InvalidOperationException>(() => reservation.Consume(1m, Now));
    }

    [Fact]
    public void Release_ReturnsTheStillHeldQuantity()
    {
        var reservation = CreateReservation();
        reservation.Consume(4m, Now);

        var released = reservation.Release(Now);

        // Only the remainder was still being withheld; the consumed part already left.
        Assert.Equal(6m, released);
        Assert.Equal(ReservationStatus.Released, reservation.Status);
    }

    [Fact]
    public void Release_OfASoftReservation_ReleasesNoStock()
    {
        var reservation = CreateReservation(strength: ReservationStrength.Soft);

        var released = reservation.Release(Now);

        // A soft claim never withheld anything, so there is nothing to give back.
        Assert.Equal(0m, released);
        Assert.Equal(ReservationStatus.Released, reservation.Status);
    }

    [Fact]
    public void Release_Twice_Throws()
    {
        var reservation = CreateReservation();
        reservation.Release(Now);

        Assert.Throws<InvalidOperationException>(() => reservation.Release(Now));
    }

    [Fact]
    public void Release_AsExpired_RecordsTheExpiredStatus()
    {
        var reservation = CreateReservation();

        reservation.Release(Now, expired: true);

        Assert.Equal(ReservationStatus.Expired, reservation.Status);
    }

    [Fact]
    public void IsExpired_OnlyOncePastTheExpiry()
    {
        var reservation = CreateReservation(expiresAt: Now.AddHours(1));

        Assert.False(reservation.IsExpired(Now));
        Assert.True(reservation.IsExpired(Now.AddHours(2)));
    }

    [Fact]
    public void IsExpired_IsFalseWithoutAnExpiry()
    {
        var reservation = CreateReservation();

        Assert.False(reservation.IsExpired(Now.AddYears(1)));
    }

    [Fact]
    public void IsExpired_IsFalseOnceClosed()
    {
        var reservation = CreateReservation(expiresAt: Now.AddHours(1));
        reservation.Release(Now);

        Assert.False(reservation.IsExpired(Now.AddHours(2)));
    }
}
