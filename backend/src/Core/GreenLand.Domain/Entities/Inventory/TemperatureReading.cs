using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Inventory;

namespace GreenLand.Domain.Entities.Inventory;

/// <summary>How a reading reached the system (spec §27). Bears on how much weight to give it.</summary>
public enum TemperatureReadingSource
{
    /// <summary>A person read a thermometer and typed it in.</summary>
    Manual = 1,

    /// <summary>A connected sensor or datalogger reported it.</summary>
    Sensor = 2,

    /// <summary>Downloaded from a shipment logger after delivery.</summary>
    ShipmentLogger = 3,
}

/// <summary>
/// One temperature observation for a storage location (spec §27).
///
/// Readings are append-only, like the stock ledger and for the same reason: a cold-chain record whose
/// history can be edited proves nothing to an inspector. A reading that was wrong is superseded by a
/// later one, never overwritten.
///
/// Whether a reading is in range is computed against the location's own declared limits at the moment
/// it is recorded, and <b>stored</b> rather than re-derived — the limits can legitimately be changed
/// later, and a reading that was an excursion when it happened does not stop having been one because
/// somebody widened the range afterwards.
/// </summary>
public sealed class TemperatureReading : AuditableEntity
{
    public Guid WarehouseId { get; private set; }

    public Guid? LocationId { get; private set; }

    public decimal TemperatureCelsius { get; private set; }

    public decimal? HumidityPercent { get; private set; }

    public DateTimeOffset ReadingAt { get; private set; }

    public TemperatureReadingSource Source { get; private set; }

    /// <summary>Sensor or datalogger identifier, where one reported this.</summary>
    public string? DeviceReference { get; private set; }

    public Guid? RecordedByUserId { get; private set; }

    /// <summary>The limits in force when this was taken, frozen so history stays readable.</summary>
    public decimal? MinAllowedCelsius { get; private set; }

    public decimal? MaxAllowedCelsius { get; private set; }

    public bool IsExcursion { get; private set; }

    public string? Notes { get; private set; }

    private TemperatureReading()
    {
    }

    public static TemperatureReading Create(
        Guid warehouseId,
        decimal temperatureCelsius,
        DateTimeOffset readingAt,
        TemperatureReadingSource source = TemperatureReadingSource.Manual,
        Guid? locationId = null,
        decimal? minAllowedCelsius = null,
        decimal? maxAllowedCelsius = null,
        decimal? humidityPercent = null,
        string? deviceReference = null,
        Guid? recordedByUserId = null,
        string? notes = null)
    {
        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        if (temperatureCelsius is < -100m or > 100m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(temperatureCelsius),
                "That reading is outside any plausible range for hospital storage; check the units.");
        }

        if (humidityPercent is < 0m or > 100m)
            throw new ArgumentOutOfRangeException(nameof(humidityPercent), "Humidity is a percentage.");

        if (minAllowedCelsius is { } min && maxAllowedCelsius is { } max && min > max)
            throw new ArgumentException("The minimum allowed temperature exceeds the maximum.", nameof(minAllowedCelsius));

        var reading = new TemperatureReading
        {
            WarehouseId = warehouseId,
            LocationId = locationId,
            TemperatureCelsius = temperatureCelsius,
            HumidityPercent = humidityPercent,
            ReadingAt = readingAt,
            Source = source,
            DeviceReference = string.IsNullOrWhiteSpace(deviceReference) ? null : deviceReference.Trim(),
            RecordedByUserId = recordedByUserId,
            MinAllowedCelsius = minAllowedCelsius,
            MaxAllowedCelsius = maxAllowedCelsius,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        reading.IsExcursion =
            (minAllowedCelsius is { } lower && temperatureCelsius < lower)
            || (maxAllowedCelsius is { } upper && temperatureCelsius > upper);

        if (reading.IsExcursion)
        {
            reading.AddDomainEvent(new TemperatureExcursionDetectedDomainEvent(
                reading.Id, warehouseId, locationId, temperatureCelsius,
                minAllowedCelsius, maxAllowedCelsius, readingAt));
        }

        return reading;
    }

    /// <summary>How far outside the range this reading fell, in degrees. Zero when in range.</summary>
    public decimal DeviationCelsius =>
        MinAllowedCelsius is { } min && TemperatureCelsius < min ? min - TemperatureCelsius
        : MaxAllowedCelsius is { } max && TemperatureCelsius > max ? TemperatureCelsius - max
        : 0m;
}

public enum ExcursionStatus
{
    /// <summary>Detected, nobody has judged the effect on the stock yet.</summary>
    Open = 1,

    /// <summary>Under review — stock is held while somebody decides.</summary>
    UnderReview = 2,

    /// <summary>Reviewed: the stock is fine and has been released.</summary>
    ResolvedStockUsable = 3,

    /// <summary>Reviewed: the stock is compromised and quarantined for disposal.</summary>
    ResolvedStockCompromised = 4,
}

/// <summary>
/// A period during which a location was outside its temperature range, and the decision about the
/// stock that was in it (spec §27).
///
/// The reason this is its own aggregate rather than a flag on a reading: an excursion is an *interval*,
/// not an instant. A fridge that sat at 12°C for six hours and one that touched 9°C for ninety seconds
/// are not the same event, and a vaccine's stability depends on the duration and the peak, not on the
/// count of readings that happened to be taken.
///
/// The decision it carries is deliberately not automatic. Whether stock survived an excursion depends
/// on the product — some vaccines tolerate hours above range, others minutes — and that is a
/// pharmacist's judgement against the manufacturer's stability data, not something a threshold in an
/// inventory system can infer.
/// </summary>
public sealed class TemperatureExcursion : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid WarehouseId { get; private set; }

    public Guid? LocationId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>Furthest excursion from the allowed range during the interval. Drives severity.</summary>
    public decimal PeakTemperatureCelsius { get; private set; }

    public decimal? MinAllowedCelsius { get; private set; }

    public decimal? MaxAllowedCelsius { get; private set; }

    public ExcursionStatus Status { get; private set; }

    public int ReadingCount { get; private set; }

    public Guid? ReviewedByUserId { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    /// <summary>The stability assessment. Genuinely narrative — it cites manufacturer guidance.</summary>
    public string? ReviewNotes { get; private set; }

    private TemperatureExcursion()
    {
    }

    public static TemperatureExcursion Open(
        Func<Guid, string> numberFactory,
        Guid warehouseId,
        Guid? locationId,
        DateTimeOffset startedAt,
        decimal peakTemperatureCelsius,
        decimal? minAllowedCelsius,
        decimal? maxAllowedCelsius)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (warehouseId == Guid.Empty)
            throw new ArgumentException("Warehouse is required.", nameof(warehouseId));

        var excursion = new TemperatureExcursion
        {
            WarehouseId = warehouseId,
            LocationId = locationId,
            StartedAt = startedAt,
            PeakTemperatureCelsius = peakTemperatureCelsius,
            MinAllowedCelsius = minAllowedCelsius,
            MaxAllowedCelsius = maxAllowedCelsius,
            Status = ExcursionStatus.Open,
            ReadingCount = 1,
        };

        var number = numberFactory(excursion.Id);
        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Excursion number is required.", nameof(numberFactory));
        excursion.Number = number.Trim();

        return excursion;
    }

    /// <summary>
    /// Folds another out-of-range reading into this excursion. Keeps the worst reading rather than the
    /// latest: the peak is what a stability assessment is made against.
    /// </summary>
    public void RecordReading(decimal temperatureCelsius, DateTimeOffset readingAt)
    {
        if (Status is ExcursionStatus.ResolvedStockUsable or ExcursionStatus.ResolvedStockCompromised)
            throw new InvalidOperationException("That excursion has already been reviewed and closed.");

        ReadingCount++;

        var wasAbove = MaxAllowedCelsius is { } max && PeakTemperatureCelsius > max;
        var wasBelow = MinAllowedCelsius is { } min && PeakTemperatureCelsius < min;

        // Worse means further from the range in whichever direction this excursion is running.
        if (wasAbove && temperatureCelsius > PeakTemperatureCelsius)
            PeakTemperatureCelsius = temperatureCelsius;
        else if (wasBelow && temperatureCelsius < PeakTemperatureCelsius)
            PeakTemperatureCelsius = temperatureCelsius;

        if (readingAt > (EndedAt ?? StartedAt))
            EndedAt = readingAt;
    }

    /// <summary>The location came back into range. The excursion still needs reviewing.</summary>
    public void Close(DateTimeOffset endedAt)
    {
        if (Status is ExcursionStatus.ResolvedStockUsable or ExcursionStatus.ResolvedStockCompromised)
            return;

        EndedAt = endedAt;

        if (Status == ExcursionStatus.Open)
            Status = ExcursionStatus.UnderReview;
    }

    /// <summary>
    /// Records the stability judgement. Whether stock survived depends on the product and the
    /// manufacturer's data, so this always takes a human decision and a reason — never a computed one.
    /// </summary>
    public void Review(bool stockIsUsable, Guid? reviewedByUserId, DateTimeOffset reviewedAt, string reviewNotes)
    {
        if (Status is ExcursionStatus.ResolvedStockUsable or ExcursionStatus.ResolvedStockCompromised)
            throw new InvalidOperationException("That excursion has already been reviewed.");

        if (string.IsNullOrWhiteSpace(reviewNotes))
        {
            throw new ArgumentException(
                "A stability assessment needs its reasoning recorded; it is what an inspector asks for.",
                nameof(reviewNotes));
        }

        Status = stockIsUsable ? ExcursionStatus.ResolvedStockUsable : ExcursionStatus.ResolvedStockCompromised;
        ReviewedByUserId = reviewedByUserId;
        ReviewedAt = reviewedAt;
        ReviewNotes = reviewNotes.Trim();
        EndedAt ??= reviewedAt;

        AddDomainEvent(new TemperatureExcursionReviewedDomainEvent(
            Id, Number, WarehouseId, LocationId, stockIsUsable, PeakTemperatureCelsius, DurationMinutes, reviewedAt));
    }

    /// <summary>How long the location was out of range. Null while it is still out of range.</summary>
    public int? DurationMinutes =>
        EndedAt is { } ended ? (int)Math.Max(0, (ended - StartedAt).TotalMinutes) : null;

    /// <summary>True while the location is still outside its range.</summary>
    public bool IsOngoing => Status == ExcursionStatus.Open && EndedAt is null;
}
