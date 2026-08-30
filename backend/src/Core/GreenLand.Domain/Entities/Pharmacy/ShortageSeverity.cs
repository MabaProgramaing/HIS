namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// How badly a medication is short (spec §40). Typed rather than free text so a shortage board can be
/// sorted by what actually needs a decision today.
/// </summary>
public enum ShortageSeverity
{
    /// <summary>Available, but constrained — conserve or restrict.</summary>
    Limited = 1,

    /// <summary>Cover is short enough that substitution has to be planned now.</summary>
    Critical = 2,

    /// <summary>Nothing obtainable; every open order needs an alternative or a cancellation.</summary>
    Unavailable = 3,
}
