using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Inventory;

/// <summary>
/// Raised the moment a reading falls outside a location's allowed range (spec §27, §36). Time-critical
/// by nature: the value of knowing a fridge has failed decays by the minute, so consumers are expected
/// to alert rather than queue this for a morning report.
/// </summary>
public sealed class TemperatureExcursionDetectedDomainEvent(
    Guid temperatureReadingId,
    Guid warehouseId,
    Guid? locationId,
    decimal temperatureCelsius,
    decimal? minAllowedCelsius,
    decimal? maxAllowedCelsius,
    DateTimeOffset readingAt) : IDomainEvent
{
    public Guid TemperatureReadingId { get; } = temperatureReadingId;

    public Guid WarehouseId { get; } = warehouseId;

    public Guid? LocationId { get; } = locationId;

    public decimal TemperatureCelsius { get; } = temperatureCelsius;

    public decimal? MinAllowedCelsius { get; } = minAllowedCelsius;

    public decimal? MaxAllowedCelsius { get; } = maxAllowedCelsius;

    public DateTimeOffset ReadingAt { get; } = readingAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Raised when somebody has judged what an excursion did to the stock (spec §27, §36).
///
/// Carries the peak and the duration rather than just the verdict, because that is what a downstream
/// consumer needs to make its own call — a pharmacy system may hold a stricter line for one product
/// than the warehouse took for the batch as a whole.
/// </summary>
public sealed class TemperatureExcursionReviewedDomainEvent(
    Guid temperatureExcursionId,
    string number,
    Guid warehouseId,
    Guid? locationId,
    bool stockIsUsable,
    decimal peakTemperatureCelsius,
    int? durationMinutes,
    DateTimeOffset reviewedAt) : IDomainEvent
{
    public Guid TemperatureExcursionId { get; } = temperatureExcursionId;

    public string Number { get; } = number;

    public Guid WarehouseId { get; } = warehouseId;

    public Guid? LocationId { get; } = locationId;

    public bool StockIsUsable { get; } = stockIsUsable;

    public decimal PeakTemperatureCelsius { get; } = peakTemperatureCelsius;

    public int? DurationMinutes { get; } = durationMinutes;

    public DateTimeOffset ReviewedAt { get; } = reviewedAt;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
