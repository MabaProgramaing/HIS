using System.Text.RegularExpressions;

namespace GreenLand.Application.Tests.Common;

/// <summary>
/// Every GitHub Actions job in this repository must run on the self-hosted runner (HIS-101, owner
/// R-017).
///
/// This is a test rather than a code review habit because the failure mode is silent: a job pinned
/// to a GitHub-hosted image does not fail loudly on the thing it was meant to check — it fails in
/// seconds with a billing annotation, months after the minutes were refused (2026-09-12), and the
/// commit it was supposed to verify goes unverified. The same applies to an expression that can
/// *select* a hosted image: <c>BUILD_ON_HOSTED</c> read fine and could never have run.
///
/// It guards the workflow files, not the runner, so it is honest about what it proves: that nothing
/// in <c>.github/workflows</c> asks for a runner the account cannot use.
///
/// <para>
/// HIS-243 added a second family of assertions to the same file, for the same reason: the deploy
/// workflow's baseline links were wrong in a way that read correctly. Two of the five target ids
/// were copied from the Baseline3 line with only the trailing name edited, so links 4 and 5
/// compared against <c>20260922175616</c> — a timestamp that every production database was already
/// past — printed <c>SKIP: already at or past</c>, and never ran their adopt scripts. The Baseline5
/// history row was therefore never inserted, the API found that migration pending on boot, ran it
/// against a schema that already had every table, and crash-looped on
/// <c>42P07 relation "Accounts" already exists</c>. Nothing in the build, the tests or the deploy
/// log's own error lines pointed at a wrong string literal.
/// </para>
/// </summary>
public class WorkflowRunnerGuardTests
{
    private static readonly Regex RunsOn = new(@"^\s*runs-on:\s*(?<value>.+?)\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant);

    /// <summary>A <c>run_link</c> invocation, which is the definition line excluded by the required
    /// whitespace before its first argument, and comment lines excluded by the leading <c>#</c>.</summary>
    private static readonly Regex RunLinkCall = new(@"^[ \t]*run_link[ \t]+(?<args>\S.*?)[ \t]*$", RegexOptions.Multiline | RegexOptions.CultureInvariant);

    /// <summary>An EF migration id: a 14-digit timestamp and a name.</summary>
    private static readonly Regex MigrationId = new(@"(?<id>\d{14}_[A-Za-z0-9]+)", RegexOptions.CultureInvariant);

    /// <summary>
    /// The anchor the derivation is keyed on, in both this test and <c>deploy.yml</c>: the
    /// <c>baseline</c> constant each adopt script declares, which is the id it INSERTs into
    /// <c>__EFMigrationsHistory</c>.
    ///
    /// <para>
    /// It is deliberately not "the only id in the file" and not "the last one". Every adopt script
    /// also names the id it RETIRES — <c>last_retired</c> or <c>last_legacy</c>, the bound of its
    /// <c>DELETE</c> — and <c>adopt-baseline-4.sql</c> names Baseline3 in a comment on top of that,
    /// so both of those rules would pick a wrong id or be ambiguous.
    /// <see cref="EveryAdoptScript_DeclaresOneInsertedId_AndAlsoNamesTheIdItRetires"/> holds that
    /// reasoning to the files.
    /// </para>
    /// </summary>
    private static readonly Regex AdoptScriptInsertedId = new(@"^[ \t]*baseline[ \t]+constant[ \t]+text[ \t]*:=[ \t]*'(?<id>[^']*)'", RegexOptions.Multiline | RegexOptions.CultureInvariant);

    /// <summary>
    /// The same anchor as it must appear inside <c>deploy.yml</c>'s own extraction, so the two cannot
    /// be changed apart. It is matched loosely enough to survive a change of dialect — the shell's
    /// pattern is written in POSIX bracket expressions and this one is .NET — but it still requires
    /// an extraction command and all four tokens of the declaration on one line, so a comment
    /// mentioning the word cannot satisfy it.
    /// </summary>
    private static readonly Regex WorkflowUsesTheAnchor = new(
        @"^[^\r\n]*\b(?:sed|grep|awk)\b[^\r\n]*baseline[^\r\n]*constant[^\r\n]*text[^\r\n]*:=",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    [Fact]
    public void EveryJob_RunsOnTheSelfHostedRunner()
    {
        var offenders = new List<string>();

        foreach (var file in WorkflowFiles())
        {
            var lines = File.ReadAllLines(file);

            for (var i = 0; i < lines.Length; i++)
            {
                var match = RunsOn.Match(lines[i]);

                if (!match.Success)
                    continue;

                var value = match.Groups["value"].Value.Trim().Trim('\'', '"');

                // Either the bare label or a label list that includes it -- `[self-hosted, greenland-vm]`
                // pins the job to the production box's runner, which is still self-hosted. Any list
                // without "self-hosted" (e.g. `[ubuntu-latest]`) is a hosted job and still fails.
                var labels = value.StartsWith('[') && value.EndsWith(']')
                    ? value[1..^1].Split(',').Select(label => label.Trim().Trim('\'', '"')).ToArray()
                    : [value];

                if (!labels.Contains("self-hosted", StringComparer.Ordinal))
                    offenders.Add($"{Path.GetFileName(file)}:{i + 1} runs-on: {value}");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "Every workflow job must run on the self-hosted runner; GitHub-hosted minutes are refused "
            + "billing, so a hosted job never runs. Offending lines:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, offenders));
    }

    /// <summary>A workflow with no <c>runs-on:</c> at all would pass the guard above vacuously.</summary>
    [Fact]
    public void TheGuard_ActuallyReadsTheWorkflows()
    {
        var files = WorkflowFiles();

        Assert.NotEmpty(files);
        Assert.All(files, file => Assert.Contains("runs-on:", File.ReadAllText(file), StringComparison.Ordinal));
    }

    /// <summary>
    /// The assertion HIS-243 exists for: whatever id a deploy link compares the database against
    /// must be the id its own adopt script inserts. A link that targets anything else either skips
    /// a migration the database needs (links 4 and 5, which is how production went down) or runs a
    /// script against a schema that has moved past it.
    /// </summary>
    [Fact]
    public void EveryDeployLink_ComparesAgainstTheBaselineIdItsAdoptScriptInserts()
    {
        var offenders = new List<string>();
        var links = DeployLinks();

        foreach (var link in links)
        {
            var inserted = InsertedIdOf(link.AdoptScript);

            if (link.LiteralTarget is null)
            {
                // The workflow derives the target at run time. That is only trustworthy while its
                // extraction is keyed on the same declaration this test reads.
                if (!WorkflowUsesTheAnchor.IsMatch(DeployWorkflowText()))
                {
                    offenders.Add(
                        $"deploy.yml:{link.LineNumber} carries no target literal, so it must derive one, "
                        + "but deploy.yml contains no extraction anchored on the adopt script's "
                        + "`baseline constant text :=` declaration.");
                }

                continue;
            }

            if (link.LiteralTarget != inserted)
            {
                offenders.Add(
                    $"deploy.yml:{link.LineNumber} compares against {link.LiteralTarget}, but "
                    + $"{link.AdoptScriptArgument} inserts {inserted}.");
            }
        }

        Assert.True(
            offenders.Count == 0,
            "Every deploy link must compare the database against the baseline id its own adopt script "
            + "inserts. A link targeting an earlier id reports \"already at or past\", skips its adopt "
            + "script, and leaves the history row absent — the API then finds that migration pending "
            + "and runs it against a schema that already has every table. Offending links:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, offenders));
    }

    /// <summary>
    /// The production failure stated as one comparison. <c>Program.cs</c> calls <c>Migrate()</c> on
    /// every boot, so the newest baseline migration still present in the repository is exactly the
    /// one EF will find pending when the deploy has not inserted its row. The last deploy link is
    /// the one that inserts it, so those two ids are the same id or the API cannot start.
    /// </summary>
    [Fact]
    public void TheLastDeployLink_TargetsTheNewestBaselineMigrationInTheRepository()
    {
        var newest = NewestBaselineMigrationId();
        var lastLink = DeployLinks()[^1];
        var target = lastLink.LiteralTarget ?? InsertedIdOf(lastLink.AdoptScript);

        Assert.Equal(newest, target);
    }

    /// <summary>
    /// Acceptance (b) of HIS-243, and the reason the class cannot come back: a target that is
    /// written down twice can disagree with itself, and the copy in YAML is the one no test and no
    /// compiler reads. The adopt script is the single authority.
    ///
    /// <para>
    /// This reads every line the shell executes, not only the <c>run_link</c> calls, so reintroducing
    /// the literal anywhere — a variable, a second comparison, a hand-rolled <c>psql</c> — fails here
    /// too. Comment lines are exempt on purpose: this file already records the ids involved in the
    /// 2026-09-23 incident the same way, they are a dated account of what happened rather than a
    /// value anything reads, and stripping them would make the next reader of a deploy failure
    /// poorer. Nothing a comment says can skip a link.
    /// </para>
    /// </summary>
    [Fact]
    public void NoExecutableLineOfTheDeployWorkflow_CarriesABaselineIdAsALiteral()
    {
        var lines = File.ReadAllLines(DeployWorkflowPath());
        var offenders = new List<string>();

        for (var i = 0; i < lines.Length; i++)
        {
            var code = lines[i];
            var comment = code.IndexOf('#');

            if (comment >= 0)
                code = code[..comment];

            if (code.Trim().Length == 0)
                continue;

            foreach (var id in MigrationId.Matches(code).Select(match => match.Groups["id"].Value))
                offenders.Add($"deploy.yml:{i + 1} carries the literal {id}");
        }

        Assert.True(
            offenders.Count == 0,
            "No executable line of the deploy workflow may carry a baseline migration id as a literal; "
            + "each link must derive it from its adopt script, which already declares it once as the id "
            + "it inserts. Offending lines:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, offenders));
    }

    /// <summary>
    /// What makes the derivation rule correct rather than convenient. Each adopt script declares
    /// exactly one inserted id, and each also names a different id that it retires — so a rule of
    /// "the only id in the file" would find no answer and "the last id in the file" would not
    /// reliably find the inserted one. Only the declaration is unambiguous, and an empty result
    /// would be worse than a wrong one: <c>reached()</c> would compare against the empty string,
    /// which every row satisfies, and every link would be skipped.
    /// </summary>
    [Fact]
    public void EveryAdoptScript_DeclaresOneInsertedId_AndAlsoNamesTheIdItRetires()
    {
        var scripts = AdoptScripts();

        Assert.NotEmpty(scripts);

        foreach (var script in scripts)
        {
            var text = File.ReadAllText(script);
            var name = Path.GetFileName(script);

            var declared = AdoptScriptInsertedId.Matches(text).Select(m => m.Groups["id"].Value).ToList();

            Assert.True(
                declared.Count == 1,
                $"{name} must declare exactly one `baseline constant text := '<id>'`; found {declared.Count}: "
                + string.Join(", ", declared));

            Assert.False(
                string.IsNullOrWhiteSpace(declared[0]),
                $"{name} declares an empty baseline id, which would make reached() compare against '' and skip every link.");

            Assert.Contains(
                $"VALUES (baseline, tool_version)",
                text,
                StringComparison.Ordinal);

            var allIds = MigrationId.Matches(text).Select(m => m.Groups["id"].Value).Distinct().ToList();

            Assert.True(
                allIds.Count > 1,
                $"{name} names only one migration id, so this test can no longer show why the "
                + "derivation must be anchored on the declaration rather than on \"the only id in the file\".");
        }
    }

    /// <summary>
    /// The non-vacuity floor, and the part that survives a sixth squash: every adopt script in
    /// <c>backend/deploy</c> is run by exactly one link, and every link names an adopt script that
    /// exists. Adding <c>adopt-baseline-6.sql</c> without its <c>run_link</c> line fails here rather
    /// than on the next deploy.
    /// </summary>
    [Fact]
    public void EveryAdoptScript_IsRunByExactlyOneDeployLink()
    {
        var links = DeployLinks();

        Assert.NotEmpty(links);

        var referenced = links.Select(link => Path.GetFileName(link.AdoptScript)).ToList();
        var onDisk = AdoptScripts().Select(Path.GetFileName).ToList();

        var runTwice = referenced.GroupBy(name => name, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key} is run by {group.Count()} links")
            .ToList();

        Assert.True(
            runTwice.Count == 0,
            "Each adopt script belongs to exactly one link, and a link that names another link's script "
            + "targets that script's baseline instead of its own:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, runTwice));

        var neverRun = onDisk.Except(referenced, StringComparer.Ordinal).ToList();
        var missing = referenced.Except(onDisk, StringComparer.Ordinal).ToList();

        Assert.True(
            neverRun.Count == 0 && missing.Count == 0,
            "Every adopt script in backend/deploy must be run by a link in deploy.yml, and every link "
            + "must name one that exists. A sixth squash that adds its script without its link leaves "
            + "the database one baseline behind on the next deploy."
            + Environment.NewLine
            + $"On disk but run by no link: {(neverRun.Count == 0 ? "none" : string.Join(", ", neverRun))}"
            + Environment.NewLine
            + $"Named by a link but not on disk: {(missing.Count == 0 ? "none" : string.Join(", ", missing))}");

        Assert.All(links, link => Assert.True(
            File.Exists(link.AdoptScript),
            $"deploy.yml:{link.LineNumber} names {link.AdoptScriptArgument}, which is not on disk at {link.AdoptScript}."));
    }

    private sealed record DeployLink(int LineNumber, string AdoptScriptArgument, string AdoptScript, string? LiteralTarget);

    private static List<DeployLink> DeployLinks()
    {
        var path = DeployWorkflowPath();
        var lines = File.ReadAllLines(path);
        var links = new List<DeployLink>();

        for (var i = 0; i < lines.Length; i++)
        {
            var match = RunLinkCall.Match(lines[i]);

            if (!match.Success)
                continue;

            var args = match.Groups["args"].Value
                .Split(' ', '\t')
                .Select(argument => argument.Trim().Trim('\'', '"'))
                .Where(argument => argument.Length > 0)
                .ToList();

            var adoptArgument = args.FirstOrDefault(argument => argument.Contains("adopt-baseline", StringComparison.Ordinal));

            Assert.True(
                adoptArgument is not null,
                $"deploy.yml:{i + 1} calls run_link without naming an adopt script: {lines[i].Trim()}");

            // Any migration id written on the invocation itself is a second copy of the target — the
            // shape HIS-243 removed.
            var literal = MigrationId.Matches(lines[i])
                .Select(idMatch => idMatch.Groups["id"].Value)
                .FirstOrDefault();

            links.Add(new DeployLink(
                i + 1,
                adoptArgument!,
                ResolveDeployPath(adoptArgument!),
                literal));
        }

        return links;
    }

    private static string InsertedIdOf(string adoptScript)
    {
        Assert.True(File.Exists(adoptScript), $"No adopt script at {adoptScript}.");

        var declared = AdoptScriptInsertedId.Matches(File.ReadAllText(adoptScript))
            .Select(match => match.Groups["id"].Value)
            .ToList();

        Assert.True(
            declared.Count == 1,
            $"{Path.GetFileName(adoptScript)} must declare exactly one baseline id; found {declared.Count}.");

        return declared[0];
    }

    /// <summary>The newest <c>*_Baseline*</c> migration in the repository, by the timestamp prefix EF
    /// itself orders by — the one <c>Migrate()</c> finds pending when its history row is missing.</summary>
    private static string NewestBaselineMigrationId()
    {
        var migrations = Path.Combine(
            RepositoryRoot(), "backend", "src", "Infrastructure", "GreenLand.Persistence", "Migrations");

        Assert.True(Directory.Exists(migrations), $"No migrations directory at {migrations}.");

        var baselines = Directory.EnumerateFiles(migrations, "*_Baseline*.cs", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileNameWithoutExtension)
            .Where(name => name is not null && !name.EndsWith(".Designer", StringComparison.Ordinal))
            .Select(name => name!)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(baselines);

        return baselines[^1];
    }

    private static IReadOnlyList<string> AdoptScripts()
    {
        var deploy = Path.Combine(RepositoryRoot(), "backend", "deploy");

        Assert.True(Directory.Exists(deploy), $"No deploy directory at {deploy}.");

        return [.. Directory.EnumerateFiles(deploy, "adopt-baseline*.sql", SearchOption.TopDirectoryOnly)];
    }

    /// <summary>The workflow's paths are relative to the deployed application directory, which holds
    /// the <c>deploy/</c> folder copied out of <c>backend/</c>.</summary>
    private static string ResolveDeployPath(string argument) =>
        Path.Combine(RepositoryRoot(), "backend", argument.Replace('/', Path.DirectorySeparatorChar));

    private static string DeployWorkflowText() => File.ReadAllText(DeployWorkflowPath());

    private static string DeployWorkflowPath()
    {
        var path = Path.Combine(RepositoryRoot(), ".github", "workflows", "deploy.yml");

        Assert.True(File.Exists(path), $"No deploy workflow at {path}.");

        return path;
    }

    private static IReadOnlyList<string> WorkflowFiles()
    {
        var workflows = Path.Combine(RepositoryRoot(), ".github", "workflows");

        Assert.True(Directory.Exists(workflows), $"No workflow directory at {workflows}.");

        return
        [
            .. Directory.EnumerateFiles(workflows, "*.yml", SearchOption.TopDirectoryOnly),
            .. Directory.EnumerateFiles(workflows, "*.yaml", SearchOption.TopDirectoryOnly),
        ];
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, ".github", "workflows")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException(".github/workflows not found above " + AppContext.BaseDirectory);
    }
}
