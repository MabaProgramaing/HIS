using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Roles;

/// <summary>
/// A role may not grant a permission code that nothing enforces (HIS-222).
///
/// <para>
/// <b>What this would have caught.</b> Both baseline roles — <c>Employee</c> and <c>Manager</c>, the two
/// every employee with a linked account receives — granted <c>hr:workflows:access</c>, declared in the
/// catalogue as <i>"decide workflow steps assigned to you, delegate your approvals, and view your pending
/// approvals"</i>. That code was <b>referenced nowhere</b>: not in <c>GreenLand.Application</c>, not in
/// <c>GreenLand.API</c>, not in any of the nine frontend projects. Every capability it described is
/// enforced on <c>workflow:*</c> instead, and <b>no seeded role granted a single one of those</b>. So an
/// administrator — who holds everything by construction — saw a working inbox and nobody else did.
/// </para>
///
/// <para>
/// <b>Why it was invisible to every existing check.</b> The code <i>was</i> in the catalogue, so the grant
/// referenced a declared code, the role seeded cleanly, the permissions list rendered it, and the role
/// editor showed an administrator a plausible sentence describing exactly the capability the user did not
/// have. Declared and granted and enforced are three different registries, and only the first two were
/// ever compared. <b>This is the third comparison.</b>
/// </para>
///
/// <para>
/// <b>Direction matters.</b> An unenforced grant is a promise the product does not keep — a lockout, not
/// an escalation, which is exactly why nothing ever reported it. Nobody gains access they should not have;
/// a whole audience simply cannot reach what was built for them.
/// </para>
/// </summary>
public class IdentitySeederGrantCoverageTests
{
    /// <summary>
    /// Granted codes that deliberately have no reference outside the seeder, each with its reason. A named
    /// list rather than an inferred rule, the shape <c>DomainEventHandlerCoverageTests</c> established: an
    /// inferred exemption disappears silently when the code moves, and this list is meant to be read.
    /// </summary>
    private static readonly Dictionary<string, string> KnownGrantsWithNoEnforcement = new(StringComparer.Ordinal)
    {
        ["module:shell"] =
            "DELIBERATELY UNTOUCHED, and reported rather than fixed (HIS-222 put it out of scope on purpose). "
            + "It is declared, granted to Technical Administrator, and referenced nowhere in the backend or in "
            + "his-shell -- but unlike hr:workflows:access it may be intentional: the launcher may be open to "
            + "any authenticated user, in which case the code is a label for a capability no guard needs to "
            + "check. Removing it could lock people out of the shell, and the direction of that risk is the "
            + "opposite of the lockout this task fixed, so it wants its own block with its own evidence.",
    };

    [Fact]
    public void EveryCodeGrantedByABaselineRole_IsEnforcedSomewhereOutsideTheSeeder()
    {
        var granted = IdentitySeeder.BaselineRoles
            .SelectMany(role => role.PermissionCodes.Select(code => (role.Name, Code: code)))
            .ToList();

        // A population this size is the point: if the reflection above broke, every assertion below would
        // pass over an empty set and this file would be worse than nothing.
        Assert.True(
            granted.Count >= 250,
            $"Only {granted.Count} grants were found across {IdentitySeeder.BaselineRoles.Length} baseline "
            + "roles; the selector is wrong, and an empty set would make the assertion below vacuous.");

        var corpus = SourceCorpus();

        var unenforced = granted
            .Where(g => !KnownGrantsWithNoEnforcement.ContainsKey(g.Code))
            .Where(g => !corpus.Any(file => file.Contains(g.Code, StringComparison.Ordinal)))
            .Select(g => $"  {g.Name} grants {g.Code}")
            .Distinct(StringComparer.Ordinal)
            .OrderBy(line => line, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            unenforced.Count == 0,
            "These roles grant permission codes that NOTHING enforces -- not a handler, not a controller, "
            + "not a frontend route guard. A grant naming a code nothing checks is a promise the product "
            + "does not keep: the role reads as though it confers the capability and confers nothing. Give "
            + "the code an enforcement point, grant the codes that are actually enforced instead, or add it "
            + $"to {nameof(KnownGrantsWithNoEnforcement)} with a reason:"
            + Environment.NewLine + string.Join(Environment.NewLine, unenforced));
    }

    [Fact]
    public void TheAllowListHoldsNoCodeThatIsAlreadyEnforced()
    {
        // The other direction, or the list stops describing the code. An entry that has since gained an
        // enforcement point must come off, otherwise the next reader trusts an exemption that is stale.
        var corpus = SourceCorpus();

        var nowEnforced = KnownGrantsWithNoEnforcement.Keys
            .Where(code => corpus.Any(file => file.Contains(code, StringComparison.Ordinal)))
            .ToList();

        Assert.True(
            nowEnforced.Count == 0,
            "These codes are now enforced somewhere but are still listed as exempt -- remove them, so the "
            + $"list keeps meaning what it says: {string.Join(", ", nowEnforced)}");
    }

    [Fact]
    public void TheAllowListNamesNoCodeThatNoRoleGrants()
    {
        // And an entry for a code nothing grants any more is dead weight that reads as a live concern.
        var granted = IdentitySeeder.BaselineRoles
            .SelectMany(role => role.PermissionCodes)
            .ToHashSet(StringComparer.Ordinal);

        var vanished = KnownGrantsWithNoEnforcement.Keys.Where(code => !granted.Contains(code)).ToList();

        Assert.True(
            vanished.Count == 0,
            "These codes are listed as granted-but-unenforced, but no baseline role grants them any more: "
            + string.Join(", ", vanished));
    }

    /// <summary>
    /// Every backend and frontend source file, with the seeder itself excluded — the seeder is the
    /// <i>declaring</i> and <i>granting</i> side, so counting it would make the test tautological.
    ///
    /// <para>
    /// <b>The frontend has to be in scope, and that is a finding rather than a convenience.</b> The
    /// <c>module:*</c> codes the baseline roles grant are enforced by Angular route guards and by nothing
    /// in the backend at all — <c>module:hr</c> lives only in <c>his-hr/src/app/app.routes.ts</c>. A
    /// backend-only search would report five false lockouts and bury the one real one.
    /// </para>
    /// </summary>
    private static List<string> SourceCorpus()
    {
        var root = RepositoryRoot();
        var seeder = Path.GetFullPath(Path.Combine(
            root, "backend", "src", "Infrastructure", "GreenLand.Persistence", "Seed", "IdentitySeeder.cs"));

        var roots = new[]
        {
            Path.Combine(root, "backend", "src"),
            Path.Combine(root, "frontend"),
        };

        // Build output and dependencies would both make the search lie: bin/obj contain a compiled copy of
        // the seeder's own string literals, and node_modules is 300MB of things that are not this codebase.
        var excluded = new[] { "bin", "obj", "node_modules", "dist", ".angular", ".nx", "coverage" };

        var files = roots
            .Where(Directory.Exists)
            .SelectMany(dir => Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories))
            .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                           || path.EndsWith(".ts", StringComparison.OrdinalIgnoreCase)
                           || path.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            .Where(path => !excluded.Any(segment =>
                path.Contains(Path.DirectorySeparatorChar + segment + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            .Where(path => !string.Equals(Path.GetFullPath(path), seeder, StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.True(
            files.Count >= 2000,
            $"Only {files.Count} source files were found under {root}; the corpus is wrong, and a corpus "
            + "that is too small reports enforced codes as unenforced.");

        return files.Select(File.ReadAllText).ToList();
    }

    /// <summary>Walks up from the test assembly, the way <c>JwtSecretStrengthTests</c> does.</summary>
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
