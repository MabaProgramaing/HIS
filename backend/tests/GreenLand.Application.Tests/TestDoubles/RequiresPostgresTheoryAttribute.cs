namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>The <see cref="RequiresPostgresFactAttribute"/> rule for a theory: skips, never fails, without a server.</summary>
public sealed class RequiresPostgresTheoryAttribute : TheoryAttribute
{
    public RequiresPostgresTheoryAttribute()
    {
        if (RequiresPostgresFactAttribute.UnavailableReason is { } reason)
        {
            Skip = reason;
        }
    }
}
