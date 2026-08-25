namespace GreenLand.Domain.Entities.Hr;

/// <summary>Doubles as the plan's current status: <see cref="InProgress"/>/<see cref="Extended"/> are the
/// two open states, <see cref="Successful"/>/<see cref="Unsuccessful"/> are the two closed outcomes (spec
/// §69).</summary>
public enum PipOutcome
{
    InProgress,
    Successful,
    Unsuccessful,
    Extended
}
