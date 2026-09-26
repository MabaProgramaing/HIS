using GreenLand.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Reservations;

/// <summary>
/// The reservation number cannot overflow its column (HIS-143).
///
/// <para>
/// <b>The defect.</b> <c>ReserveAsync</c> built <c>"RSV-" + sourceKey</c> into a column declared
/// <c>HasMaxLength(32)</c>. Pharmacy's key is <c>PHARM-ORD-{id:N}</c>, 42 characters, so the number
/// was 46 and PostgreSQL refused it with <c>22001: value too long</c> -- on <b>every verified
/// inpatient order</b>, which is the hold HIS-074 places inside the verification transaction.
/// </para>
///
/// <para>
/// <b>Why it was invisible, which is the part worth carrying.</b> Every reservation test ran on
/// SQLite, and <b>SQLite does not enforce varchar lengths at all</b>. The path had never executed
/// against a real database. That is why the regression test below is
/// <see cref="RequiresPostgresFactAttribute"/> and not a <c>Fact</c>: a SQLite test cannot observe a
/// column-length constraint, so a green one would prove nothing about the bug it is meant to pin and
/// would rebuild exactly the blindness that hid it.
/// </para>
/// </summary>
public class ReservationNumberTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 9, 23, 12, 0, 0, TimeSpan.Zero));

    private Guid _itemId;
    private Guid _warehouseId;

    /// <summary>Pharmacy's production key, verbatim from <c>PharmacyReservationFeature</c>.</summary>
    private static string PharmacyKey(Guid orderId) => $"PHARM-ORD-{orderId:N}";

    // ---- The rule itself, which needs no database ------------------------------------------------

    [Fact]
    public void AKeyThatAlreadyFits_IsReturnedUntouched()
    {
        // This is what makes the change backward-compatible: every number that exists today was
        // short enough to be inserted, so every one of them still hashes to itself and every replay
        // still finds the reservation it made.
        Assert.Equal("RSV-SHORT-KEY", InventoryStockGateway.ReservationNumber("SHORT-KEY"));

        var exactlyThirtyTwo = new string('K', 28);
        Assert.Equal(32, ("RSV-" + exactlyThirtyTwo).Length);
        Assert.Equal("RSV-" + exactlyThirtyTwo, InventoryStockGateway.ReservationNumber(exactlyThirtyTwo));
    }

    [Fact]
    public void TheRealPharmacyKey_FitsTheColumn_AndStaysRecognisable()
    {
        var number = InventoryStockGateway.ReservationNumber(PharmacyKey(Guid.NewGuid()));

        Assert.Equal(32, number.Length);

        // Readable on purpose: a bare hash would fit just as well and tell the person reading a hold
        // nothing about what it is a hold for.
        Assert.StartsWith("RSV-PHARM-ORD-", number, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryKeyInTheCodebaseToday_FitsAfterTheFix()
    {
        // Measured from the source rather than assumed -- these are the shapes that reach a stock
        // request, and the longest is 77 characters.
        string[] keys =
        [
            $"PHARM-ORD-{Guid.NewGuid():N}",
            $"PHARM-CU-{Guid.NewGuid():N}",
            $"PHARM-DL-{Guid.NewGuid():N}",
            $"PHARM-DL-{Guid.NewGuid():N}-L2",
            $"PHARM-DL-{Guid.NewGuid():N}-REV",
            $"CONTROLLED-DESTRUCTION:{Guid.NewGuid():N}",
            $"DESTRUCTION:{Guid.NewGuid():N}:{Guid.NewGuid():N}",
        ];

        Assert.All(keys, key => Assert.True(
            InventoryStockGateway.ReservationNumber(key).Length <= 32,
            $"'{key}' still produces a number longer than the column."));
    }

    [Fact]
    public void TheSameKey_AlwaysProducesTheSameNumber()
    {
        // The number *is* the idempotency key. If it were not deterministic, a replay would place a
        // second hold on the same stock instead of finding the first.
        var key = PharmacyKey(Guid.NewGuid());

        Assert.Equal(InventoryStockGateway.ReservationNumber(key), InventoryStockGateway.ReservationNumber(key));
    }

    [Fact]
    public void TwoKeysThatShareAPrefix_StillGetDifferentNumbers()
    {
        // Truncation alone would collapse these two into one number and make two different orders
        // share a hold. The hash is over the whole key, which is what stops that.
        var first = PharmacyKey(Guid.NewGuid());
        var second = PharmacyKey(Guid.NewGuid());

        var a = InventoryStockGateway.ReservationNumber(first);
        var b = InventoryStockGateway.ReservationNumber(second);

        Assert.NotEqual(a, b);
    }

    // ---- The regression, against a database that actually enforces the column --------------------

    [RequiresPostgresFact]
    public async Task ThePharmacyKey_NoLongerOverflowsTheColumn()
    {
        await StockOnHandAsync(10m);

        var orderId = Guid.NewGuid();
        var gateway = Gateway();

        // Inside a transaction because the gateway takes the inventory advisory lock, and HIS-181 made
        // that a precondition rather than a sentence on an interface. This call used to run outside one,
        // so the lock it took was released inside its own statement -- the test passed and the
        // serialisation it appeared to have was imaginary. One transaction around the reserve and the
        // save is also exactly what TransactionBehavior wraps around the command in production.
        //
        // The Result is not the proof: ReserveAsync does not save, so the row has to actually reach
        // PostgreSQL for the column length to be enforced at all. Before HIS-143 that save threw
        // 22001: value too long for type character varying(32).
        var reserved = await _fixture.UnitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                var result = await gateway.ReserveAsync(
                    new StockReservationRequest(
                        _itemId, _warehouseId, 4m, PharmacyKey(orderId), "PharmacyOrder", orderId),
                    ct);

                await _fixture.UnitOfWork.SaveChangesAsync(ct);

                return result;
            },
            CancellationToken.None);

        Assert.True(reserved.IsSuccess, reserved.IsFailure ? reserved.FirstError.Message : null);

        _fixture.DbContext.ChangeTracker.Clear();

        var stored = await _fixture.DbContext.StockReservations.SingleAsync(r => r.Id == reserved.Value);
        Assert.True(stored.Number.Length <= 32, $"'{stored.Number}' would not fit the column.");
    }

    [RequiresPostgresFact]
    public async Task ReplayingThatKey_FindsTheSameHold_RatherThanPlacingASecond()
    {
        await StockOnHandAsync(10m);

        var orderId = Guid.NewGuid();
        var key = PharmacyKey(orderId);

        // Two transactions, because in production these are two commands and TransactionBehavior gives
        // each its own. The gateway takes the inventory advisory lock, which HIS-181 requires a
        // transaction for; before that these two calls ran outside one and the lock protected nothing.
        //
        // ReserveAsync does not save -- the caller's unit of work does, inside the same transaction.
        // Without that save the replay queries a row that is still only in the change tracker and places
        // a second hold, which is the bug this test asserts against.
        var first = await _fixture.UnitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                var result = await Gateway().ReserveAsync(
                    new StockReservationRequest(_itemId, _warehouseId, 4m, key, "PharmacyOrder", orderId), ct);

                await _fixture.UnitOfWork.SaveChangesAsync(ct);

                return result;
            },
            CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();

        var replay = await _fixture.UnitOfWork.ExecuteInTransactionAsync(
            ct => Gateway().ReserveAsync(
                new StockReservationRequest(_itemId, _warehouseId, 4m, key, "PharmacyOrder", orderId), ct),
            CancellationToken.None);

        Assert.True(first.IsSuccess, first.IsFailure ? first.FirstError.Message : null);
        Assert.True(replay.IsSuccess, replay.IsFailure ? replay.FirstError.Message : null);

        // The truncated number still has to work as the idempotency key it doubles as.
        Assert.Equal(first.Value, replay.Value);
    }

    // ---- Setup -----------------------------------------------------------------------------------

    public async Task InitializeAsync()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        await _fixture.DbContext.SaveChangesAsync();

        _itemId = item.Id;
        _warehouseId = warehouse.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    private InventoryStockGateway Gateway() =>
        new(_fixture.DbContext, _fixture.ConcurrencyLock, _clock, _fixture.DocumentNumberGenerator);

    /// <summary>Puts stock on hand as Available, the way an inspected receipt would.</summary>
    private async Task StockOnHandAsync(decimal quantity)
    {
        var receipt = InventoryTransaction.Create(
            InventoryTransactionType.Receipt, _itemId, _warehouseId, quantity, stockStatus: StockStatus.Available);

        await _fixture.UnitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, CancellationToken.None);
        await StockBalanceProjector.ApplyAsync(_fixture.DbContext, receipt, CancellationToken.None);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        _fixture.DbContext.ChangeTracker.Clear();
    }

    public async Task DisposeAsync() => await _fixture.DisposeAsync();
}
