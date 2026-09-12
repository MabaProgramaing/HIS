using Npgsql;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>
/// A fact that needs a real PostgreSQL server, and skips instead of failing when there is none.
///
/// Skipping rather than failing is deliberate. These tests exist to cover what SQLite cannot do, and
/// the rest of the suite -- 2,000-odd tests -- must still run on a laptop with no database
/// installed. A red suite that means "you have not installed Postgres" trains people to ignore red.
/// CI is where this should be a hard requirement, by making sure the server is there.
/// </summary>
public sealed class RequiresPostgresFactAttribute : FactAttribute
{
    private static readonly Lazy<string?> Unavailable = new(Probe, isThreadSafe: true);

    /// <summary>Why the server is unreachable, probed once per test run; null when it is there.</summary>
    internal static string? UnavailableReason => Unavailable.Value;

    public RequiresPostgresFactAttribute()
    {
        if (Unavailable.Value is { } reason)
        {
            Skip = reason;
        }
    }

    private static string? Probe()
    {
        try
        {
            using var connection = new NpgsqlConnection($"{PostgresFixture.ServerConnectionString};Database=postgres;Timeout=3");
            connection.Open();

            return null;
        }
        catch (Exception ex)
        {
            return $"No PostgreSQL server reachable ({ex.GetType().Name}: {ex.Message}). "
                + "Set GREENLAND_TEST_POSTGRES to point at one.";
        }
    }
}
