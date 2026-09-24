using System.Text.RegularExpressions;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// Every paged list query ends its ordering with a unique key (HIS-208).
///
/// <para>
/// <b>Why it matters.</b> A page is <c>ORDER BY … OFFSET … LIMIT …</c>. When the ordering key is not
/// unique, the database is free to break ties differently between two requests — so a row on the boundary
/// of page 1 can appear again on page 2, or never appear at all. Nothing is corrupted and nothing errors;
/// the reader simply never sees a record that exists. <c>Name</c> was the sharpest exposure here: two
/// employees or candidates sharing a name is ordinary.
/// </para>
///
/// <para>
/// <b>Why a source scan.</b> The ordering and the paging are usually in different statements — the query
/// is built up as <c>query = query.Where(…)</c>, ordered in one statement, and paged in another — so there
/// is no runtime object to interrogate and no type that encodes "ordered by something unique". The estate
/// already guards this way where reflection cannot reach (<c>PharmacyPlanCoverageTests</c> reads the
/// CHANGELOG, <c>IntegrationEventCommandDispatchCoverageTests</c> reads handler sources).
/// </para>
///
/// <para>
/// <b>What it cannot see</b>, stated rather than left to be discovered: it matches ordering clauses by text
/// in the same file as the paging, so an ordering applied through a shared helper or an extension method
/// would be invisible to it, and a "unique" key is recognised only by the name <c>Id</c> — a query ordered
/// by some other genuinely unique column reads as an offender and has to be listed below.
/// </para>
/// </summary>
public sealed class PagedListOrderingCoverageTests
{
    /// <summary>
    /// Paged queries whose ordering deliberately does not end in an <c>Id</c>, each with the reason.
    ///
    /// <para>
    /// Named rather than inferred, the shape <c>ApproverIdentityCoverageTests</c> established, and
    /// <see cref="TheAllowListHoldsNothingThatIsNowTiebroken"/> fails when an entry stops being an offender
    /// so it cannot outlive the problem it excuses.
    /// </para>
    /// </summary>
    private static readonly Dictionary<string, string> KnownWithoutAnIdTiebreaker = new(StringComparer.Ordinal)
    {
        ["GetExpiringMandatoryTrainingsQueryHandler.cs"] =
            "A row is one (employee, course) pair built in memory, so neither id alone is the key; it ends "
            + "ThenBy(EmployeeId).ThenBy(CourseId), which is unique for the pair.",
        ["ReportRowBuilder.cs"] =
            "Pages a materialised List<Dictionary<string, object?>>, not a query: Skip/Take over a list are "
            + "deterministic by construction, and a row has no key to order by. See its own doc comment.",
    };

    [Fact]
    public void EveryPagedListQuery_EndsItsOrderingWithAUniqueKey()
    {
        var offenders = new List<string>();

        foreach (var (file, text) in PagedFiles())
        {
            var name = Path.GetFileName(file);
            if (KnownWithoutAnIdTiebreaker.ContainsKey(name))
                continue;

            if (!OrdersByIdSomewhere(text))
                offenders.Add(name);
        }

        Assert.True(
            offenders.Count == 0,
            "These paged list queries never order by a unique key, so two requests can return overlapping or "
            + "gapped pages. End the ordering with the row's Id, or add the file to "
            + $"KnownWithoutAnIdTiebreaker with the reason:{Environment.NewLine}  "
            + string.Join(Environment.NewLine + "  ", offenders.OrderBy(o => o, StringComparer.Ordinal)));
    }

    [Fact]
    public void TheAllowListHoldsNothingThatIsNowTiebroken()
    {
        var stale = KnownWithoutAnIdTiebreaker.Keys
            .Where(name => PagedFiles()
                .Any(f => Path.GetFileName(f.File) == name && OrdersByIdSomewhere(f.Text)))
            .ToList();

        Assert.True(
            stale.Count == 0,
            "These are on the allow-list but now order by an Id. Remove them: " + string.Join(", ", stale));
    }

    [Fact]
    public void TheScanFoundTheEndpointsItIsMeantToCover()
    {
        // Asserted rather than assumed: if the paging idiom changed, every test here would pass vacuously.
        Assert.True(PagedFiles().Count > 80, $"Only {PagedFiles().Count} paged files found; the scan has probably stopped matching.");
    }

    // ---- The scan ------------------------------------------------------------------------------------

    private static readonly Regex Paged = new(@"\.Skip\(\((?:request\.PageNumber|pageNumber) - 1\)", RegexOptions.Compiled);

    /// <summary>
    /// Either spelling of an ordering that names an <c>Id</c> anywhere in its key list.
    ///
    /// <para>
    /// <b>Anywhere, not last</b>, and that is the correct test: once a unique key appears the ordering is
    /// already total, and whatever follows it can never change the order. Four handlers order by
    /// <c>orderby r.Id descending</c> as their <i>first</i> key and were flagged as offenders until this
    /// said so.
    /// </para>
    /// </summary>
    private static readonly Regex OrderedById = new(
        @"(ThenBy|ThenByDescending|OrderBy|OrderByDescending)\s*\(\s*\w+\s*=>\s*[\w.]*\bId\s*\)|orderby[^\n]*\bId\b",
        RegexOptions.Compiled | RegexOptions.Multiline);

    private static bool OrdersByIdSomewhere(string text) => OrderedById.IsMatch(text);

    private static List<(string File, string Text)> PagedFiles()
    {
        var root = Path.Combine(RepositoryRoot(), "backend", "src");

        return Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(f => (File: f, Text: File.ReadAllText(f)))
            .Where(f => Paged.IsMatch(f.Text))
            .ToList();
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CHANGELOG.md")))
                return directory.FullName;
        }

        throw new InvalidOperationException("CHANGELOG.md not found above " + AppContext.BaseDirectory);
    }
}
