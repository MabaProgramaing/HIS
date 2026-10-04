using System.Text.RegularExpressions;

namespace GreenLand.Application.Tests.Common;

/// <summary>
/// The pharmacy implementation plan's phase table has to account for every pharmacy task that has
/// shipped (HIS-132).
///
/// <para>
/// <b>Why this guard exists.</b> The table went stale exactly once and it took a controller
/// pre-check to notice: the doc described phases 0-9 while phases 15 and 16 were being built on top
/// of it. A table that lags the code is worse than no table, because a reader trusts it. This test
/// is what makes the lag impossible to merge.
/// </para>
///
/// <para>
/// <b>The id set is derived, never hand-kept.</b> A guard whose expected list is typed in by hand
/// rots the same way the thing it guards does -- somebody updates the code, the doc and the list in
/// three places or in one. So the ids come from <c>CHANGELOG.md</c>, which owner rule R-006 requires
/// every task to add an entry to, and a task counts as pharmacy when its own entry names a pharmacy
/// path. Nothing here is maintained by hand except the table being checked.
/// </para>
///
/// <para>
/// <b>What it cannot catch, stated so nobody reads more into a green run than is there.</b> It checks
/// <i>membership</i>, not description: a phase row covering HIS-103 to HIS-132 satisfies it whatever
/// the row's prose claims those tasks did. It cannot see a task that touched pharmacy without saying
/// so in its CHANGELOG entry, nor one with no entry at all. And it cannot tell that a range covers an
/// id which was never built. Those are the limits of deriving from prose; the alternative -- deriving
/// from git history -- is not available to a unit test that must run from a source tarball.
/// </para>
/// </summary>
public sealed class PharmacyPlanCoverageTests
{
    /// <summary>A path that only a pharmacy change would name in its own CHANGELOG entry.</summary>
    private static readonly string[] PharmacyMarkers =
    [
        "Features/Pharmacy",
        "Entities/Pharmacy",
        "Configurations/Pharmacy",
        "Controllers/Pharmacy",
        "his-pharmacy",
    ];

    [Fact]
    public void ThePhaseTable_AccountsForEveryPharmacyTaskThatHasShipped()
    {
        var covered = CoveredIds();
        var shipped = PharmacyTaskIds();

        // If this is empty the guard proves nothing, so it is asserted rather than assumed: a
        // CHANGELOG that moved or changed heading format would otherwise make this pass vacuously.
        Assert.True(shipped.Count > 20, $"Only {shipped.Count} pharmacy tasks were found in CHANGELOG.md; the parser has probably stopped matching.");

        var missing = shipped.Where(id => !covered.Contains(id)).OrderBy(id => id).ToList();

        Assert.True(
            missing.Count == 0,
            "PHARMACY_IMPLEMENTATION_PLAN.md's phase table does not account for these pharmacy tasks: "
            + string.Join(", ", missing.Select(id => $"HIS-{id:D3}"))
            + ". Add them to a phase row (a range such as `HIS-103…132` counts) or widen an existing one.");
    }

    [Fact]
    public void ThePhaseTable_IsReadableAsRangesAndSingles()
    {
        // The parser understands two shapes and no others. If somebody writes a third, this says so
        // rather than quietly covering nothing -- which is how a guard starts passing for free.
        var covered = CoveredIds();

        Assert.NotEmpty(covered);
        Assert.Contains(71, covered);
        Assert.Contains(100, covered);
    }

    // ---- Deriving the two sets ---------------------------------------------------------------------

    /// <summary>Every task id the phase table accounts for, with ranges expanded.</summary>
    private static HashSet<int> CoveredIds()
    {
        var table = PhaseTable();
        var covered = new HashSet<int>();

        // `HIS-071…100`, `HIS-103...132`, `HIS-071-100`: an en dash, an ellipsis or a hyphen.
        foreach (Match range in Regex.Matches(table, @"HIS-(\d{3})\s*(?:…|\.\.\.|–|—|-)\s*(?:HIS-)?(\d{3})"))
        {
            var from = int.Parse(range.Groups[1].Value);
            var to = int.Parse(range.Groups[2].Value);

            for (var id = Math.Min(from, to); id <= Math.Max(from, to); id++)
                covered.Add(id);
        }

        foreach (Match single in Regex.Matches(table, @"HIS-(\d{3})"))
            covered.Add(int.Parse(single.Groups[1].Value));

        return covered;
    }

    /// <summary>
    /// Every task whose own CHANGELOG entry names a pharmacy path. Derived rather than listed, so the
    /// guard cannot rot the way the table it protects did.
    /// </summary>
    private static IReadOnlyCollection<int> PharmacyTaskIds()
    {
        var changelog = File.ReadAllText(Path.Combine(RepositoryRoot(), "CHANGELOG.md"));

        // Entries are `## HIS-126 · title · date`, newest first; each runs to the next heading.
        var headings = Regex.Matches(changelog, @"^## HIS-(\d{3})\b", RegexOptions.Multiline).ToList();
        var ids = new List<int>();

        for (var i = 0; i < headings.Count; i++)
        {
            var start = headings[i].Index;
            var end = i + 1 < headings.Count ? headings[i + 1].Index : changelog.Length;
            var body = changelog[start..end];

            if (PharmacyMarkers.Any(marker => body.Contains(marker, StringComparison.OrdinalIgnoreCase)))
                ids.Add(int.Parse(headings[i].Groups[1].Value));
        }

        return ids.Distinct().ToList();
    }

    /// <summary>Just the "Phase status" section, so a task id mentioned in prose elsewhere does not count.</summary>
    private static string PhaseTable()
    {
        var plan = File.ReadAllText(Path.Combine(
            RepositoryRoot(), "docs", "backend", "Pharmacy", "PHARMACY_IMPLEMENTATION_PLAN.md"));

        var start = plan.IndexOf("## Phase status", StringComparison.Ordinal);
        Assert.True(start >= 0, "PHARMACY_IMPLEMENTATION_PLAN.md has no '## Phase status' section.");

        var end = plan.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        return end < 0 ? plan[start..] : plan[start..end];
    }

    /// <summary>Walks up from the test assembly, the way <c>WorkflowRunnerGuardTests</c> does.</summary>
    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CHANGELOG.md")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("CHANGELOG.md not found above " + AppContext.BaseDirectory);
    }
}
