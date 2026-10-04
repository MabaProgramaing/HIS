using System.Text.RegularExpressions;

namespace GreenLand.Application.Tests.Common;

/// <summary>
/// Two things about <c>ci.yml</c> that a comment claimed and the configuration contradicted (HIS-242).
///
/// <para>
/// <b>Why this is a test and not a review note.</b> Both failures were invisible from the file. The comment
/// above <c>setup-buildx-action</c> said <i>"the box's daemon builds these; its layer cache persists between
/// runs"</i> — and with no <c>driver:</c> key that action builds in a throwaway <c>docker-container</c> builder
/// whose BuildKit cache lives inside the container and dies with the job. Run 218's log shows both ends of it:
/// <c>buildx create --driver docker-container</c> at 15:09:13, <c>buildx rm</c> at 15:17:07 — and the price
/// three times over, with the 189.60 MB SDK layer pulled in full, <c>dotnet restore</c> in full and
/// <c>dotnet publish</c> in full at 296.8 s. Nothing failed; the build just paid for a cache it never had.
/// </para>
///
/// <para>
/// <b>And the second one killed CI outright.</b> On a serial self-hosted box a full run needed ~48 minutes
/// while commits arrived every ~22, so <c>cancel-in-progress</c> ended every run before it finished and the
/// counter reached 218 with no verdict produced all day. The images job — a deploy-shape check that waits for
/// the two jobs it needs and then spends ~15 minutes — is what pushed a run past the interval between pushes.
/// </para>
///
/// <para>
/// Both guards read the workflow text, so they are honest about what they prove: that the file still says what
/// HIS-242 decided, not that a runner behaves.
/// </para>
/// </summary>
public class WorkflowRunnerGuardBuildCacheTests
{
    private static readonly Regex BuildxSetup = new(
        @"^\s*-\s*uses:\s*docker/setup-buildx-action", RegexOptions.CultureInvariant);

    private static readonly Regex StepStart = new(@"^\s*-\s", RegexOptions.CultureInvariant);

    [Fact]
    public void EveryBuildxSetup_ChoosesItsDriver_BecauseTheDefaultThrowsTheCacheAway()
    {
        var found = 0;
        var offenders = new List<string>();

        foreach (var file in WorkflowFiles())
        {
            var lines = File.ReadAllLines(file);

            for (var i = 0; i < lines.Length; i++)
            {
                if (!BuildxSetup.IsMatch(lines[i]))
                    continue;

                found++;

                // The `with:` block of this step only -- the next `- ` line is the next step, and a driver
                // named after it belongs to something else.
                var declaresDriver = false;

                for (var j = i + 1; j < lines.Length && !StepStart.IsMatch(lines[j]); j++)
                {
                    if (lines[j].Contains("driver:", StringComparison.Ordinal))
                    {
                        declaresDriver = true;
                        break;
                    }
                }

                if (!declaresDriver)
                    offenders.Add($"{Path.GetFileName(file)}:{i + 1}");
            }
        }

        // The floor. A guard whose population has fallen to zero passes every assertion under it, which is
        // how a check survives the thing it was checking being renamed or removed.
        Assert.True(found > 0, "No docker/setup-buildx-action step found at all -- this guard has stopped reading anything.");

        Assert.True(
            offenders.Count == 0,
            "docker/setup-buildx-action with no `driver:` builds in a throwaway docker-container builder, and "
            + "BuildKit's cache lives inside that container -- so it is created and destroyed with the job, "
            + "and every run pulls, restores and publishes from scratch. Name the driver: `driver: docker` "
            + "builds on the box's own daemon and reuses its persistent layer cache (and is how deploy.yml "
            + "builds these images), or keep docker-container and add an explicit cache-from/cache-to. "
            + "Offending steps: " + string.Join(", ", offenders));
    }

    [Fact]
    public void TheImagesJob_IsNotAPerCommitGate()
    {
        var ci = File.ReadAllLines(Path.Combine(RepositoryRoot(), ".github", "workflows", "ci.yml"));

        var start = Array.FindIndex(ci, line => line.StartsWith("  images:", StringComparison.Ordinal));

        Assert.True(start >= 0, "ci.yml has no `images:` job -- if it was renamed, rename it here too.");

        var condition = (string?)null;

        for (var i = start + 1; i < ci.Length && !Regex.IsMatch(ci[i], @"^  \S"); i++)
        {
            // Job-level keys are indented four spaces. Matching any `if:` would pick up the cleanup
            // step's own `if: always()` further down and fail a correctly configured job -- which is
            // exactly what happened the first time this test was run.
            if (ci[i].StartsWith("    if:", StringComparison.Ordinal))
                condition = ci[i].Trim();
        }

        Assert.NotNull(condition);

        // Named explicitly rather than "has some if:", because an `if:` that happened to be always-true would
        // put the 15-minute job back on every push and this test would still be green. It stays reachable by
        // hand; it no longer runs on main, where deploy.yml builds the same two images minutes later on the same
        // box (the main arm was the same ~15 minutes spent twice) -- see the next test for what moved there.
        Assert.Contains("workflow_dispatch", condition, StringComparison.Ordinal);
        Assert.DoesNotContain("refs/heads/main", condition, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDeploy_RunsTheSmokeCheckTheImagesJobNoLongerRunsOnMain()
    {
        // The API's refuse-to-start-without-configuration check used to run on main in the images job. With that
        // job off main, the deploy's build is the only place it runs before production -- so it must be there,
        // next to the build of the image it checks.
        var deploy = File.ReadAllText(Path.Combine(RepositoryRoot(), ".github", "workflows", "deploy.yml"));

        Assert.Contains("docker build -t greenland-his-api:latest", deploy, StringComparison.Ordinal);
        Assert.Contains("api-smoke", deploy, StringComparison.Ordinal);
        Assert.Contains("failed to start", deploy, StringComparison.Ordinal);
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
