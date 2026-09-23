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
/// </summary>
public class WorkflowRunnerGuardTests
{
    private static readonly Regex RunsOn = new(@"^\s*runs-on:\s*(?<value>.+?)\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant);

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

                if (value != "self-hosted")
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
