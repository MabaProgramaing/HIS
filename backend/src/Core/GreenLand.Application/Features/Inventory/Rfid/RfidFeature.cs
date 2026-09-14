using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Rfid;

// ---- DTOs --------------------------------------------------------------------------------------

public sealed record RfidTagDto(
    Guid Id,
    string Epc,
    string Scheme,
    string? DecodedGtin,
    string? DecodedSerial,
    Guid? ItemId,
    string? ItemCode,
    string? ItemName,
    string? ItemArabicName,
    Guid? StockLotId,
    string? LotNumber,
    Guid? StockSerialId,
    string? SerialNumber,
    string Status,
    DateTimeOffset AssignedAt,
    Guid? LastSeenWarehouseId,
    string? LastSeenWarehouseName,
    DateTimeOffset? LastSeenAt);

public sealed record RfidReadDto(
    Guid Id,
    string Epc,
    string ReaderCode,
    DateTimeOffset ReadAt,
    Guid? WarehouseId,
    string? WarehouseName,
    Guid? LocationId,
    int? SignalStrength,
    Guid? RfidTagId,
    Guid? ItemId,
    string? ItemCode,
    string? ItemName,
    bool IsUnknownTag);

/// <summary>What one batch of reads did, so the reader estate gets a receipt rather than a 204.</summary>
public sealed record RfidIngestSummaryDto(int Accepted, int Rejected, int UnknownTags, IReadOnlyList<string> Errors);

/// <summary>What an EPC means before anything is stored — decode plus whatever is registered against it.</summary>
public sealed record EpcResolutionDto(
    string Epc,
    string Scheme,
    string? Gtin,
    string? Serial,
    string? Sscc,
    bool Registered,
    Guid? RfidTagId,
    Guid? ItemId,
    string? ItemCode,
    string? ItemName,
    IReadOnlyList<string> Warnings);

// ---- Register a tag ----------------------------------------------------------------------------

public sealed record RegisterRfidTagCommand(
    string Epc,
    Guid? ItemId = null,
    Guid? StockLotId = null,
    Guid? StockSerialId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:rfid:write";

    public string EntityName => "RfidTag";
}

/// <summary>
/// Registers a tag and records what its EPC decodes to.
///
/// The decode is done once, here, rather than on every read: a portal generates thousands of reads an
/// hour against the same handful of tags, and unpacking the same bits each time to answer "which
/// product" is work that never changes its answer.
/// </summary>
public sealed class RegisterRfidTagCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RegisterRfidTagCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RegisterRfidTagCommand request, CancellationToken cancellationToken)
    {
        var epc = EpcDecoder.Normalise(request.Epc);

        if (epc is null)
            return Result.Failure<Guid>(Error.Validation("Rfid.InvalidEpc", "An EPC is a hexadecimal identifier."));

        var alreadyRegistered = await dbContext.RfidTags.AsNoTracking()
            .AnyAsync(t => t.Epc == epc, cancellationToken);

        if (alreadyRegistered)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Rfid.EpcAlreadyRegistered", $"EPC '{epc}' is already registered to a tag."));
        }

        if (request.ItemId is { } itemId && !await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == itemId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Rfid.InvalidItem", "The specified item does not exist."));

        if (request.StockLotId is { } lotId && !await dbContext.StockLots.AsNoTracking().AnyAsync(l => l.Id == lotId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Rfid.InvalidLot", "The specified lot does not exist."));

        if (request.StockSerialId is { } serialId && !await dbContext.StockSerials.AsNoTracking().AnyAsync(s => s.Id == serialId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Rfid.InvalidSerial", "The specified serial does not exist."));

        var tag = RfidTag.Create(
            epc, dateTimeProvider.UtcNow, request.ItemId, request.StockLotId, request.StockSerialId);

        // A tag whose EPC decodes to a GTIN nobody stocks is not an error -- it may be a supplier's
        // tag on stock the hospital has not catalogued -- but binding it to the wrong item would be.
        if (tag.ItemId is null && tag.DecodedGtin is { } gtin)
        {
            var matched = await dbContext.Items.AsNoTracking()
                .Where(i => i.Gtin == gtin)
                .Select(i => (Guid?)i.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (matched is not null)
                tag.BindTo(matched, tag.StockLotId, tag.StockSerialId);
        }

        await unitOfWork.Repository<RfidTag>().AddAsync(tag, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(tag.Id);
    }
}

// ---- Bind a tag to what it is on ---------------------------------------------------------------

public sealed record BindRfidTagCommand(
    Guid Id,
    Guid? ItemId,
    Guid? StockLotId,
    Guid? StockSerialId) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:rfid:write";

    public string EntityName => "RfidTag";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.RfidTag;
}

public sealed class BindRfidTagCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<BindRfidTagCommand, Result>
{
    public async Task<Result> Handle(BindRfidTagCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RfidTag>();
        var tag = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (tag is null)
            return Result.Failure(Error.NotFound("Rfid.TagNotFound", $"Tag '{request.Id}' was not found."));

        tag.BindTo(request.ItemId, request.StockLotId, request.StockSerialId);

        repository.Update(tag);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Retire a tag ------------------------------------------------------------------------------

public sealed record RetireRfidTagCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:rfid:write";

    public string EntityName => "RfidTag";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.RfidTag;
}

public sealed class RetireRfidTagCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RetireRfidTagCommand, Result>
{
    public async Task<Result> Handle(RetireRfidTagCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<RfidTag>();
        var tag = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (tag is null)
            return Result.Failure(Error.NotFound("Rfid.TagNotFound", $"Tag '{request.Id}' was not found."));

        if (tag.Status == RfidTagStatus.Retired)
            return Result.Failure(Error.Conflict("Rfid.AlreadyRetired", "This tag is already retired."));

        tag.Retire();

        repository.Update(tag);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Ingest reads ------------------------------------------------------------------------------

public sealed record RfidReadInput(string Epc, DateTimeOffset ReadAt, int? SignalStrength = null);

public sealed record IngestRfidReadsCommand(
    string ReaderCode,
    IReadOnlyList<RfidReadInput> Reads,
    Guid? WarehouseId = null,
    Guid? LocationId = null) : ICommand<Result<RfidIngestSummaryDto>>, IRequirePermission, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:rfid:ingest";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

/// <summary>
/// Takes a batch of sightings from a reader and records them.
///
/// Deliberately <b>not</b> audited as a user action and deliberately not a stock movement. A portal
/// produces reads continuously and unattended; auditing each one would bury every real action a person
/// took, and treating each as a transfer would fill the ledger with movements that never happened.
/// What a read changes is where a tag was last seen. Anything more is a decision, and decisions are
/// made by the commands that already exist for them.
///
/// A whole batch is never rejected for one bad line. The reader cannot re-send a single read, so
/// refusing the batch loses the good ones too — each line stands or falls alone and the caller gets a
/// count of both.
/// </summary>
public sealed class IngestRfidReadsCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<IngestRfidReadsCommand, Result<RfidIngestSummaryDto>>
{
    public async Task<Result<RfidIngestSummaryDto>> Handle(
        IngestRfidReadsCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ReaderCode))
            return Result.Failure<RfidIngestSummaryDto>(Error.Validation("Rfid.NoReader", "A batch of reads has to say which reader made it."));

        if (request.Reads.Count == 0)
            return Result.Success(new RfidIngestSummaryDto(0, 0, 0, []));

        if (request.WarehouseId is { } warehouseId
            && !await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == warehouseId, cancellationToken))
        {
            return Result.Failure<RfidIngestSummaryDto>(Error.Validation("Rfid.InvalidWarehouse", "The specified warehouse does not exist."));
        }

        var normalised = request.Reads
            .Select(r => (Input: r, Epc: EpcDecoder.Normalise(r.Epc)))
            .ToList();

        var epcs = normalised.Where(r => r.Epc is not null).Select(r => r.Epc!).Distinct().ToList();

        // One query for the whole batch. A portal sends hundreds of reads at a time, and a lookup per
        // read is how a reader estate takes a database down.
        var tags = await dbContext.RfidTags
            .Where(t => epcs.Contains(t.Epc))
            .ToDictionaryAsync(t => t.Epc, cancellationToken);

        var errors = new List<string>();
        var accepted = 0;
        var unknown = 0;

        foreach (var (input, epc) in normalised)
        {
            if (epc is null)
            {
                errors.Add($"'{input.Epc}' is not a hexadecimal EPC.");
                continue;
            }

            tags.TryGetValue(epc, out var tag);

            var read = RfidRead.Create(
                epc, request.ReaderCode, input.ReadAt, request.WarehouseId, request.LocationId,
                input.SignalStrength, tag);

            dbContext.RfidReads.Add(read);
            tag?.Seen(input.ReadAt, request.WarehouseId, request.LocationId);

            accepted++;

            if (tag is null)
                unknown++;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new RfidIngestSummaryDto(accepted, errors.Count, unknown, errors));
    }
}

// ---- Resolve an EPC ----------------------------------------------------------------------------

public sealed record ResolveEpcQuery(string Epc) : IQuery<Result<EpcResolutionDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:rfid:read";
}

public sealed class ResolveEpcQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ResolveEpcQuery, Result<EpcResolutionDto>>
{
    public async Task<Result<EpcResolutionDto>> Handle(ResolveEpcQuery request, CancellationToken cancellationToken)
    {
        var epc = EpcDecoder.Normalise(request.Epc);

        if (epc is null)
            return Result.Failure<EpcResolutionDto>(Error.Validation("Rfid.InvalidEpc", "An EPC is a hexadecimal identifier."));

        var decoded = EpcDecoder.Decode(epc);
        var warnings = new List<string>();

        if (decoded.Scheme == EpcScheme.Unknown)
        {
            warnings.Add(
                "This EPC uses a scheme that is not decoded here, so it identifies a tag but not a product.");
        }

        var tag = await dbContext.RfidTags.AsNoTracking()
            .Where(t => t.Epc == epc)
            .Select(t => new { t.Id, t.ItemId, t.Status })
            .FirstOrDefaultAsync(cancellationToken);

        if (tag is null)
            warnings.Add("No tag is registered against this EPC.");
        else if (tag.Status == RfidTagStatus.Retired)
            warnings.Add("This tag was retired and should not be in circulation.");

        // Fall back to the decoded GTIN: a supplier's tag on stock the hospital does stock resolves to
        // the product even though nobody here registered the tag.
        var itemId = tag?.ItemId;

        if (itemId is null && decoded.Gtin is { } gtin)
        {
            itemId = await dbContext.Items.AsNoTracking()
                .Where(i => i.Gtin == gtin)
                .Select(i => (Guid?)i.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var item = itemId is null
            ? null
            : await dbContext.Items.AsNoTracking()
                .Where(i => i.Id == itemId)
                .Select(i => new { i.Code, i.Name })
                .FirstOrDefaultAsync(cancellationToken);

        return Result.Success(new EpcResolutionDto(
            epc, decoded.Scheme.ToString(), decoded.Gtin, decoded.Serial, decoded.Sscc,
            tag is not null, tag?.Id, itemId, item?.Code, item?.Name, warnings));
    }
}

// ---- List tags ---------------------------------------------------------------------------------

public sealed record ListRfidTagsQuery(
    string? Search = null,
    Guid? ItemId = null,
    RfidTagStatus? Status = null,
    Guid? WarehouseId = null) : IQuery<Result<IReadOnlyList<RfidTagDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:rfid:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListRfidTagsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRfidTagsQuery, Result<IReadOnlyList<RfidTagDto>>>
{
    public async Task<Result<IReadOnlyList<RfidTagDto>>> Handle(
        ListRfidTagsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RfidTags.AsNoTracking();
        query = query.InFacilityOrUnplaced(dbContext, request.FacilityId, t => t.LastSeenWarehouseId);

        if (request.ItemId is { } itemId)
            query = query.Where(t => t.ItemId == itemId);

        if (request.Status is { } status)
            query = query.Where(t => t.Status == status);

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(t => t.LastSeenWarehouseId == warehouseId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToUpperInvariant();
            query = query.Where(t =>
                t.Epc.Contains(search)
                || (t.DecodedGtin != null && t.DecodedGtin.Contains(search))
                || (t.DecodedSerial != null && t.DecodedSerial.Contains(search)));
        }

        var tags = await query
            .OrderByDescending(t => t.AssignedAt)
            .Select(t => new
            {
                t.Id, t.Epc, t.Scheme, t.DecodedGtin, t.DecodedSerial,
                t.ItemId, t.StockLotId, t.StockSerialId, t.Status, t.AssignedAt,
                t.LastSeenWarehouseId, t.LastSeenAt,
                ItemCode = dbContext.Items.Where(i => i.Id == t.ItemId).Select(i => i.Code).FirstOrDefault(),
                ItemName = dbContext.Items.Where(i => i.Id == t.ItemId).Select(i => i.Name).FirstOrDefault(),
                ItemArabicName = dbContext.Items.Where(i => i.Id == t.ItemId).Select(i => i.ArabicName).FirstOrDefault(),
                LotNumber = dbContext.StockLots.Where(l => l.Id == t.StockLotId).Select(l => l.LotNumber).FirstOrDefault(),
                SerialNumber = dbContext.StockSerials.Where(s => s.Id == t.StockSerialId).Select(s => s.SerialNumber).FirstOrDefault(),
                WarehouseName = dbContext.Warehouses.Where(w => w.Id == t.LastSeenWarehouseId).Select(w => w.Name).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        IReadOnlyList<RfidTagDto> result = tags
            .Select(t => new RfidTagDto(
                t.Id, t.Epc, t.Scheme.ToString(), t.DecodedGtin, t.DecodedSerial,
                t.ItemId, t.ItemCode, t.ItemName, t.ItemArabicName,
                t.StockLotId, t.LotNumber, t.StockSerialId, t.SerialNumber,
                t.Status.ToString(), t.AssignedAt, t.LastSeenWarehouseId, t.WarehouseName, t.LastSeenAt))
            .ToList();

        return Result.Success(result);
    }
}

// ---- List reads --------------------------------------------------------------------------------

public sealed record ListRfidReadsQuery(
    string? Epc = null,
    string? ReaderCode = null,
    Guid? WarehouseId = null,
    bool UnknownTagsOnly = false,
    int Take = 200) : IQuery<Result<IReadOnlyList<RfidReadDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:rfid:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListRfidReadsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRfidReadsQuery, Result<IReadOnlyList<RfidReadDto>>>
{
    public async Task<Result<IReadOnlyList<RfidReadDto>>> Handle(
        ListRfidReadsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RfidReads.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, r => r.WarehouseId);

        if (EpcDecoder.Normalise(request.Epc) is { } epc)
            query = query.Where(r => r.Epc == epc);

        if (!string.IsNullOrWhiteSpace(request.ReaderCode))
        {
            var readerCode = request.ReaderCode.Trim().ToUpperInvariant();
            query = query.Where(r => r.ReaderCode == readerCode);
        }

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(r => r.WarehouseId == warehouseId);

        if (request.UnknownTagsOnly)
            query = query.Where(r => r.IsUnknownTag);

        // A reader estate produces reads without limit, so the page size is capped rather than trusted.
        var take = Math.Clamp(request.Take, 1, 1000);

        var reads = await query
            .OrderByDescending(r => r.ReadAt)
            .Take(take)
            .Select(r => new
            {
                r.Id, r.Epc, r.ReaderCode, r.ReadAt, r.WarehouseId, r.LocationId,
                r.SignalStrength, r.RfidTagId, r.ItemId, r.IsUnknownTag,
                WarehouseName = dbContext.Warehouses.Where(w => w.Id == r.WarehouseId).Select(w => w.Name).FirstOrDefault(),
                ItemCode = dbContext.Items.Where(i => i.Id == r.ItemId).Select(i => i.Code).FirstOrDefault(),
                ItemName = dbContext.Items.Where(i => i.Id == r.ItemId).Select(i => i.Name).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        IReadOnlyList<RfidReadDto> result = reads
            .Select(r => new RfidReadDto(
                r.Id, r.Epc, r.ReaderCode, r.ReadAt, r.WarehouseId, r.WarehouseName, r.LocationId,
                r.SignalStrength, r.RfidTagId, r.ItemId, r.ItemCode, r.ItemName, r.IsUnknownTag))
            .ToList();

        return Result.Success(result);
    }
}
