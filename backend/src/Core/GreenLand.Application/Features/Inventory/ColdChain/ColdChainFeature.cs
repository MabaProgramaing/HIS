using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.ColdChain;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record TemperatureReadingDto(
    Guid Id,
    Guid WarehouseId,
    string WarehouseName,
    Guid? LocationId,
    string? LocationCode,
    decimal TemperatureCelsius,
    decimal? HumidityPercent,
    DateTimeOffset ReadingAt,
    TemperatureReadingSource Source,
    string? DeviceReference,
    decimal? MinAllowedCelsius,
    decimal? MaxAllowedCelsius,
    bool IsExcursion,
    decimal DeviationCelsius,
    string? Notes);

public sealed record TemperatureExcursionDto(
    Guid Id,
    string Number,
    Guid WarehouseId,
    string WarehouseName,
    Guid? LocationId,
    string? LocationCode,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    int? DurationMinutes,
    decimal PeakTemperatureCelsius,
    decimal? MinAllowedCelsius,
    decimal? MaxAllowedCelsius,
    ExcursionStatus Status,
    int ReadingCount,
    bool IsOngoing,
    Guid? ReviewedByUserId,
    DateTimeOffset? ReviewedAt,
    string? ReviewNotes);

/// <summary>
/// Current standing of every monitored location: the latest reading, and whether it is in range now.
/// Answers the only question a cold-chain screen opens with — is anything failing right this minute.
/// </summary>
public sealed record ColdChainStatusDto(
    Guid WarehouseId,
    string WarehouseName,
    Guid? LocationId,
    string? LocationCode,
    string? LocationName,
    decimal? MinAllowedCelsius,
    decimal? MaxAllowedCelsius,
    decimal? LatestTemperatureCelsius,
    DateTimeOffset? LatestReadingAt,
    bool IsCurrentlyOutOfRange,
    bool HasNeverBeenRead,
    Guid? OngoingExcursionId);

// ---- Record a reading ------------------------------------------------------------------------

public sealed record RecordTemperatureReadingCommand(
    Guid WarehouseId,
    decimal TemperatureCelsius,
    Guid? LocationId = null,
    DateTimeOffset? ReadingAt = null,
    TemperatureReadingSource Source = TemperatureReadingSource.Manual,
    decimal? HumidityPercent = null,
    string? DeviceReference = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:coldchain:record";

    public string EntityName => "TemperatureReading";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

/// <summary>
/// Records a temperature observation and maintains the excursion it belongs to (spec §27).
///
/// The excursion bookkeeping is the point. An out-of-range reading either opens a new excursion or
/// extends the one already running for that location; an in-range reading closes any that is running.
/// Treating each reading as its own incident would turn a single six-hour fridge failure into
/// forty-odd separate events, and bury the one fact that matters — how long, and how far.
///
/// The allowed range is read from the location and frozen onto the reading, so history stays readable
/// after somebody adjusts the limits.
/// </summary>
public sealed class RecordTemperatureReadingCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUserService)
    : IRequestHandler<RecordTemperatureReadingCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordTemperatureReadingCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.WarehouseId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("ColdChain.InvalidWarehouse", "The specified warehouse does not exist."));

        decimal? minAllowed = null;
        decimal? maxAllowed = null;

        if (request.LocationId is { } locationId)
        {
            var location = await dbContext.WarehouseLocations.AsNoTracking()
                .Where(l => l.Id == locationId)
                .Select(l => new { l.WarehouseId, l.MinTemperatureCelsius, l.MaxTemperatureCelsius })
                .FirstOrDefaultAsync(cancellationToken);

            if (location is null)
                return Result.Failure<Guid>(Error.Validation("ColdChain.InvalidLocation", "The specified location does not exist."));

            if (location.WarehouseId != request.WarehouseId)
            {
                return Result.Failure<Guid>(Error.Validation(
                    "ColdChain.LocationMismatch", "That location belongs to a different warehouse."));
            }

            minAllowed = location.MinTemperatureCelsius;
            maxAllowed = location.MaxTemperatureCelsius;
        }

        var readingAt = request.ReadingAt ?? dateTimeProvider.UtcNow;

        TemperatureReading reading;

        try
        {
            reading = TemperatureReading.Create(
                request.WarehouseId, request.TemperatureCelsius, readingAt, request.Source,
                request.LocationId, minAllowed, maxAllowed, request.HumidityPercent,
                request.DeviceReference, currentUserService.UserId, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ColdChain.InvalidReading", ex.Message));
        }

        await unitOfWork.Repository<TemperatureReading>().AddAsync(reading, cancellationToken);

        var ongoing = await FindOngoingExcursionAsync(dbContext, request.WarehouseId, request.LocationId, cancellationToken);

        if (reading.IsExcursion)
        {
            if (ongoing is null)
            {
                var number = await documentNumberGenerator.GenerateAsync("TEX", cancellationToken);

                var excursion = TemperatureExcursion.Open(
                    _ => number, request.WarehouseId, request.LocationId, readingAt,
                    request.TemperatureCelsius, minAllowed, maxAllowed);

                await unitOfWork.Repository<TemperatureExcursion>().AddAsync(excursion, cancellationToken);
            }
            else
            {
                ongoing.RecordReading(request.TemperatureCelsius, readingAt);
            }
        }
        else
        {
            // Back in range: the interval is over, but somebody still has to judge the stock.
            ongoing?.Close(readingAt);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reading.Id);
    }

    private static async Task<TemperatureExcursion?> FindOngoingExcursionAsync(
        IApplicationDbContext dbContext, Guid warehouseId, Guid? locationId, CancellationToken cancellationToken) =>
        await dbContext.TemperatureExcursions
            .Where(e => e.WarehouseId == warehouseId
                        && e.LocationId == locationId
                        && e.Status == ExcursionStatus.Open)
            .FirstOrDefaultAsync(cancellationToken);
}

// ---- Review an excursion ---------------------------------------------------------------------

public sealed record ReviewTemperatureExcursionCommand(Guid Id, bool StockIsUsable, string ReviewNotes)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:coldchain:review";

    public string EntityName => "TemperatureExcursion";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.TemperatureExcursion;
}

/// <summary>
/// Records the stability judgement on an excursion (spec §27).
///
/// Separately permissioned from recording readings, and deliberately so: taking a thermometer reading
/// is a routine task, while deciding that stock which sat above range is still safe to give a patient
/// is a pharmacist's call against the manufacturer's stability data. The reasoning is mandatory —
/// it is what an inspector asks for, and "it looked fine" recorded as a blank is worse than nothing.
/// </summary>
public sealed class ReviewTemperatureExcursionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : IRequestHandler<ReviewTemperatureExcursionCommand, Result>
{
    public async Task<Result> Handle(ReviewTemperatureExcursionCommand request, CancellationToken cancellationToken)
    {
        var excursion = await dbContext.TemperatureExcursions
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);

        if (excursion is null)
            return Result.Failure(Error.NotFound("ColdChain.ExcursionNotFound", $"Excursion '{request.Id}' was not found."));

        if (excursion.IsOngoing)
        {
            return Result.Failure(Error.Conflict(
                "ColdChain.StillOutOfRange",
                "That location is still out of range; the excursion cannot be assessed until it ends."));
        }

        try
        {
            excursion.Review(request.StockIsUsable, currentUserService.UserId, dateTimeProvider.UtcNow, request.ReviewNotes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("ColdChain.InvalidReview", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("ColdChain.CannotReview", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Queries ---------------------------------------------------------------------------------

public sealed record ListTemperatureReadingsQuery(
    Guid? WarehouseId = null,
    Guid? LocationId = null,
    bool ExcursionsOnly = false,
    int Limit = 100) : IQuery<Result<IReadOnlyList<TemperatureReadingDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:coldchain:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListTemperatureReadingsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListTemperatureReadingsQuery, Result<IReadOnlyList<TemperatureReadingDto>>>
{
    public async Task<Result<IReadOnlyList<TemperatureReadingDto>>> Handle(
        ListTemperatureReadingsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.TemperatureReadings.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, r => r.WarehouseId);

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(r => r.WarehouseId == warehouseId);

        if (request.LocationId is { } locationId)
            query = query.Where(r => r.LocationId == locationId);

        if (request.ExcursionsOnly)
            query = query.Where(r => r.IsExcursion);

        var rows = await (
            from r in query
            join w in dbContext.Warehouses.AsNoTracking() on r.WarehouseId equals w.Id
            join l in dbContext.WarehouseLocations.AsNoTracking() on r.LocationId equals l.Id into locations
            from l in locations.DefaultIfEmpty()
            select new { r, WarehouseName = w.Name, LocationCode = l != null ? l.Code : null })
            .ToListAsync(cancellationToken);

        var limit = request.Limit <= 0 ? 100 : request.Limit;

        // Sorted in memory: SQLite, used by the test fixture, cannot ORDER BY a DateTimeOffset column.
        var result = rows
            .OrderByDescending(x => x.r.ReadingAt)
            .Take(limit)
            .Select(x => new TemperatureReadingDto(
                x.r.Id, x.r.WarehouseId, x.WarehouseName, x.r.LocationId, x.LocationCode,
                x.r.TemperatureCelsius, x.r.HumidityPercent, x.r.ReadingAt, x.r.Source, x.r.DeviceReference,
                x.r.MinAllowedCelsius, x.r.MaxAllowedCelsius, x.r.IsExcursion, x.r.DeviationCelsius, x.r.Notes))
            .ToList();

        return Result.Success<IReadOnlyList<TemperatureReadingDto>>(result);
    }
}

public sealed record ListTemperatureExcursionsQuery(
    Guid? WarehouseId = null,
    ExcursionStatus? Status = null,
    bool UnreviewedOnly = false) : IQuery<Result<IReadOnlyList<TemperatureExcursionDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:coldchain:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListTemperatureExcursionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListTemperatureExcursionsQuery, Result<IReadOnlyList<TemperatureExcursionDto>>>
{
    public async Task<Result<IReadOnlyList<TemperatureExcursionDto>>> Handle(
        ListTemperatureExcursionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.TemperatureExcursions.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, e => e.WarehouseId);

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(e => e.WarehouseId == warehouseId);

        if (request.Status is { } status)
            query = query.Where(e => e.Status == status);

        if (request.UnreviewedOnly)
        {
            query = query.Where(e => e.Status == ExcursionStatus.Open || e.Status == ExcursionStatus.UnderReview);
        }

        var rows = await (
            from e in query
            join w in dbContext.Warehouses.AsNoTracking() on e.WarehouseId equals w.Id
            join l in dbContext.WarehouseLocations.AsNoTracking() on e.LocationId equals l.Id into locations
            from l in locations.DefaultIfEmpty()
            select new { e, WarehouseName = w.Name, LocationCode = l != null ? l.Code : null })
            .ToListAsync(cancellationToken);

        // Ongoing first: a fridge that is failing right now outranks one that failed last week.
        var result = rows
            .OrderByDescending(x => x.e.IsOngoing)
            .ThenByDescending(x => x.e.StartedAt)
            .Select(x => new TemperatureExcursionDto(
                x.e.Id, x.e.Number, x.e.WarehouseId, x.WarehouseName, x.e.LocationId, x.LocationCode,
                x.e.StartedAt, x.e.EndedAt, x.e.DurationMinutes, x.e.PeakTemperatureCelsius,
                x.e.MinAllowedCelsius, x.e.MaxAllowedCelsius, x.e.Status, x.e.ReadingCount, x.e.IsOngoing,
                x.e.ReviewedByUserId, x.e.ReviewedAt, x.e.ReviewNotes))
            .ToList();

        return Result.Success<IReadOnlyList<TemperatureExcursionDto>>(result);
    }
}

public sealed record GetColdChainStatusQuery(Guid? WarehouseId = null)
    : IQuery<Result<IReadOnlyList<ColdChainStatusDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:coldchain:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

/// <summary>
/// Where every temperature-controlled location stands right now (spec §27).
///
/// Locations that have never been read are included and flagged, not omitted. A fridge nobody has
/// recorded a reading for looks identical to a healthy one if you only list what has been measured,
/// and that silence is exactly the failure worth surfacing.
/// </summary>
public sealed class GetColdChainStatusQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetColdChainStatusQuery, Result<IReadOnlyList<ColdChainStatusDto>>>
{
    public async Task<Result<IReadOnlyList<ColdChainStatusDto>>> Handle(
        GetColdChainStatusQuery request, CancellationToken cancellationToken)
    {
        var locationsQuery = dbContext.WarehouseLocations.AsNoTracking()
            .Where(l => l.IsActive && (l.MinTemperatureCelsius != null || l.MaxTemperatureCelsius != null));
        locationsQuery = locationsQuery.InFacility(dbContext, request.FacilityId, l => l.WarehouseId);

        if (request.WarehouseId is { } warehouseId)
            locationsQuery = locationsQuery.Where(l => l.WarehouseId == warehouseId);

        var locations = await (
            from l in locationsQuery
            join w in dbContext.Warehouses.AsNoTracking() on l.WarehouseId equals w.Id
            select new
            {
                l.Id, l.WarehouseId, WarehouseName = w.Name, l.Code, l.Name,
                l.MinTemperatureCelsius, l.MaxTemperatureCelsius,
            })
            .ToListAsync(cancellationToken);

        if (locations.Count == 0)
            return Result.Success<IReadOnlyList<ColdChainStatusDto>>([]);

        var locationIds = locations.Select(l => l.Id).ToList();

        // The latest reading per location is a correlated subquery, so one row per location comes
        // back. This used to load every reading the locations ever logged -- sensor data, the one
        // table in the module that grows by the minute -- to pick one row each from it here. Latest
        // means the reading's own timestamp; the id only breaks a tie (two readings in one
        // millisecond share a v7 GUID prefix and the rest is random, which CI proved is no order).
        var readings = dbContext.TemperatureReadings.AsNoTracking().Where(r => r.LocationId != null);

        var latestByLocation = await readings
            .Where(r => locationIds.Contains(r.LocationId!.Value))
            .Where(r => r.Id == readings
                .Where(x => x.LocationId == r.LocationId)
                .OrderByDescending(x => x.ReadingAt)
                .ThenByDescending(x => x.Id)
                .Select(x => x.Id)
                .First())
            .Select(r => new { LocationId = r.LocationId!.Value, r.TemperatureCelsius, r.ReadingAt, r.IsExcursion })
            .ToDictionaryAsync(r => r.LocationId, cancellationToken);

        // One open excursion per location at most is the rule the opener enforces; the earliest is
        // the one to show should that ever be broken.
        var openExcursions = dbContext.TemperatureExcursions.AsNoTracking()
            .Where(e => e.Status == ExcursionStatus.Open && e.LocationId != null);

        var ongoingByLocation = await openExcursions
            .Where(e => locationIds.Contains(e.LocationId!.Value))
            .Where(e => e.Id == openExcursions
                .Where(x => x.LocationId == e.LocationId)
                .OrderBy(x => x.Id)
                .Select(x => x.Id)
                .First())
            .Select(e => new { LocationId = e.LocationId!.Value, e.Id })
            .ToDictionaryAsync(e => e.LocationId, e => e.Id, cancellationToken);

        var result = locations
            .Select(l =>
            {
                latestByLocation.TryGetValue(l.Id, out var latest);

                return new ColdChainStatusDto(
                    l.WarehouseId, l.WarehouseName, l.Id, l.Code, l.Name,
                    l.MinTemperatureCelsius, l.MaxTemperatureCelsius,
                    latest?.TemperatureCelsius, latest?.ReadingAt,
                    latest?.IsExcursion ?? false,
                    latest is null,
                    ongoingByLocation.GetValueOrDefault(l.Id) is var id && id != Guid.Empty ? id : null);
            })
            // Anything failing or unmonitored first; those are the rows somebody has to act on.
            .OrderByDescending(s => s.IsCurrentlyOutOfRange)
            .ThenByDescending(s => s.HasNeverBeenRead)
            .ThenBy(s => s.LocationCode)
            .ToList();

        return Result.Success<IReadOnlyList<ColdChainStatusDto>>(result);
    }
}
