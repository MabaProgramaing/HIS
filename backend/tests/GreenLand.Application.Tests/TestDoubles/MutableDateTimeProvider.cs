using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>Settable clock for tests that need to control "now" explicitly, e.g. year-rollover behavior.</summary>
public sealed class MutableDateTimeProvider(DateTimeOffset initial) : IDateTimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = initial;
}
