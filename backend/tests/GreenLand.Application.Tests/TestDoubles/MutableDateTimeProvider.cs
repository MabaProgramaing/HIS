using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>A settable clock for tests that need to simulate time actually passing (e.g. an SLA elapsing,
/// or a year-rollover) without a real <c>Thread.Sleep</c> -- <see cref="FakeDateTimeProvider"/> always
/// reflects the real, live current time and is left alone for every test that doesn't need this.</summary>
public sealed class MutableDateTimeProvider(DateTimeOffset initialUtcNow) : IDateTimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = initialUtcNow;
}
