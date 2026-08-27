using GreenLand.Application.Common.Integration;

namespace GreenLand.Application.Tests.TestDoubles;

public sealed class FakeCorrelationContext : ICorrelationContext
{
    public Guid CorrelationId { get; init; } = Guid.CreateVersion7();

    public Guid? CausationId { get; init; }
}
