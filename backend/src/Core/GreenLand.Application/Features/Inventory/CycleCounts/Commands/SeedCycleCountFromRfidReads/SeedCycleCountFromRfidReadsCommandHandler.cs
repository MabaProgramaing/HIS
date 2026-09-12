using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Commands.SeedCycleCountFromRfidReads;

/// <summary>
/// Seeds an in-progress count from portal reads. In progress, not planned: the read quantities are
/// recorded as counted quantities, and a count only accepts those once it has started -- the same
/// rule a person keying a count sheet is held to.
///
/// A tag is resolved to a line by what it is bound to, most specific first: an exact
/// (item, lot, serial) line if the count has one, else the count's plain item line, else a new line
/// at the tag's own specificity. Rolling a lot-bound tag up into an existing item line matters
/// because a count created from the ledger has one line per item; adding a second, lot-level line
/// beside it would leave the item line uncounted and post two adjustments for one shelf.
///
/// Lines the portal did not see keep a null counted quantity. That is deliberate: an item the ledger
/// expects and the reader could not find is exactly the exception a counter has to walk over and
/// confirm, and completing the count still requires every line to be counted.
/// </summary>
public sealed class SeedCycleCountFromRfidReadsCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SeedCycleCountFromRfidReadsCommand, Result<RfidSeedResultDto>>
{
    private readonly record struct LineKey(Guid ItemId, Guid? StockLotId, Guid? StockSerialId);

    public async Task<Result<RfidSeedResultDto>> Handle(
        SeedCycleCountFromRfidReadsCommand request, CancellationToken cancellationToken)
    {
        var cycleCount = await dbContext.CycleCounts
            .Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (cycleCount is null)
            return Result.Failure<RfidSeedResultDto>(Error.NotFound("CycleCount.NotFound", $"Cycle count '{request.Id}' was not found."));

        if (cycleCount.Status != CycleCountStatus.InProgress)
        {
            return Result.Failure<RfidSeedResultDto>(Error.Conflict(
                "CycleCount.NotInProgress", "Only a count in progress can be seeded from reads; start it first."));
        }

        if (request.LocationId is { } locationId)
        {
            var locationInWarehouse = await dbContext.WarehouseLocations.AsNoTracking()
                .AnyAsync(l => l.Id == locationId && l.WarehouseId == cycleCount.WarehouseId, cancellationToken);

            if (!locationInWarehouse)
            {
                return Result.Failure<RfidSeedResultDto>(Error.Validation(
                    "CycleCount.LocationNotInWarehouse", "The location does not belong to the warehouse being counted."));
            }
        }

        // Reads are filtered by place in the database and by time in memory: SQLite cannot compare
        // DateTimeOffset columns (the same constraint ExpireStaleReservations works under), and a
        // location's reads are bounded by the reader that made them.
        var placeQuery = request.LocationId is { } loc
            ? dbContext.RfidReads.AsNoTracking().Where(r => r.LocationId == loc)
            : dbContext.RfidReads.AsNoTracking().Where(r => r.WarehouseId == cycleCount.WarehouseId);

        var reads = (await placeQuery
                .Select(r => new { r.Epc, r.RfidTagId, r.ReadAt })
                .ToListAsync(cancellationToken))
            .Where(r => r.ReadAt >= request.From && r.ReadAt <= request.To)
            .ToList();

        var tagIds = reads.Where(r => r.RfidTagId is not null).Select(r => r.RfidTagId!.Value).Distinct().ToList();

        // The tag's binding as it is now, not as it was denormalised onto the read: a tag bound to its
        // lot after the portal saw it should still count against that lot.
        var tags = await dbContext.RfidTags.AsNoTracking()
            .Where(t => tagIds.Contains(t.Id))
            .Select(t => new { t.Id, t.Epc, t.Status, t.ItemId, t.StockLotId, t.StockSerialId })
            .ToDictionaryAsync(t => t.Id, cancellationToken);

        var exceptions = new List<RfidSeedExceptionDto>();
        var seenByKey = new Dictionary<LineKey, int>();
        var tagsMatched = 0;

        // One tag is one unit however many times the portal saw it; a trolley parked in front of a
        // reader produces a read a second, not a shelf full of stock.
        foreach (var group in reads.GroupBy(r => r.RfidTagId is { } id ? id.ToString() : "epc:" + r.Epc))
        {
            var first = group.First();
            var readCount = group.Count();
            var lastReadAt = group.Max(r => r.ReadAt);

            if (first.RfidTagId is not { } tagId || !tags.TryGetValue(tagId, out var tag))
            {
                exceptions.Add(new RfidSeedExceptionDto(first.Epc, RfidSeedExceptionReason.UnknownTag, readCount, lastReadAt));
                continue;
            }

            if (tag.Status == RfidTagStatus.Retired)
            {
                exceptions.Add(new RfidSeedExceptionDto(tag.Epc, RfidSeedExceptionReason.RetiredTag, readCount, lastReadAt));
                continue;
            }

            if (tag.ItemId is not { } itemId)
            {
                exceptions.Add(new RfidSeedExceptionDto(tag.Epc, RfidSeedExceptionReason.UnboundTag, readCount, lastReadAt));
                continue;
            }

            var key = new LineKey(itemId, tag.StockLotId, tag.StockSerialId);
            seenByKey[key] = seenByKey.GetValueOrDefault(key) + 1;
            tagsMatched++;
        }

        if (seenByKey.Count == 0)
        {
            return Result.Success(new RfidSeedResultDto(reads.Count, 0, 0, 0, OrderExceptions(exceptions)));
        }

        // Expected quantities for lines that have to be created, from the same ledger the count's
        // original lines were snapshotted from, at the tag's own specificity.
        var newItemIds = seenByKey.Keys.Select(k => k.ItemId).Distinct().ToList();

        var ledgerRows = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.WarehouseId == cycleCount.WarehouseId && newItemIds.Contains(t.ItemId))
            .Select(t => new { t.ItemId, t.StockLotId, t.StockSerialId, t.Type, t.Quantity })
            .ToListAsync(cancellationToken);

        decimal ExpectedFor(LineKey key) => ledgerRows
            .Where(t => t.ItemId == key.ItemId
                        && (key.StockLotId is null || t.StockLotId == key.StockLotId)
                        && (key.StockSerialId is null || t.StockSerialId == key.StockSerialId))
            .Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);

        var linesAdded = 0;
        var countedByLine = new Dictionary<Guid, decimal>();

        foreach (var (key, seen) in seenByKey)
        {
            var line = cycleCount.Lines.FirstOrDefault(l =>
                           l.ItemId == key.ItemId && l.StockLotId == key.StockLotId && l.StockSerialId == key.StockSerialId)
                       ?? cycleCount.Lines.FirstOrDefault(l =>
                           l.ItemId == key.ItemId && l.StockLotId is null && l.StockSerialId is null);

            if (line is null)
            {
                cycleCount.AddLine(key.ItemId, Math.Max(0m, ExpectedFor(key)), request.LocationId, key.StockLotId, key.StockSerialId);
                line = cycleCount.Lines.Last();
                // Reached only through the tracked parent, with a client-assigned id, EF would take the new
                // line for an existing one; it has to be marked Added (same as AddPurchaseOrderLine).
                dbContext.CycleCountLines.Add(line);
                linesAdded++;
            }

            countedByLine[line.Id] = countedByLine.GetValueOrDefault(line.Id) + seen;
        }

        // Several keys can roll up into one item line; the line is counted once, with their total.
        var linesUpdated = countedByLine.Count - linesAdded;

        foreach (var (lineId, counted) in countedByLine)
            cycleCount.RecordCount(lineId, counted);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new RfidSeedResultDto(reads.Count, tagsMatched, linesUpdated, linesAdded, OrderExceptions(exceptions)));
    }

    private static IReadOnlyList<RfidSeedExceptionDto> OrderExceptions(List<RfidSeedExceptionDto> exceptions) =>
        exceptions.OrderBy(e => e.Reason).ThenBy(e => e.Epc, StringComparer.Ordinal).ToList();
}
