using System.Globalization;
using System.Text.RegularExpressions;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;

namespace GreenLand.Application.Tests.Common.Persistence;

/// <summary>
/// HIS-060: the migration history was squashed to a baseline because 188 Designer snapshots
/// (4.06 M lines) made <c>GreenLand.Persistence</c> need more than 3 GB to compile. HIS-134 had to
/// do it a second time: Phase 15 added 29 migrations, the folder was back to 1.45 M lines, and these
/// tests had been failing unseen for thirty tasks because every task verified with a narrow filter.
///
/// HIS-141 did it a third time, for the same reason and on schedule rather than late: Phase 16's
/// eleven migrations put the folder at 688,287 lines, over the budget these tests set.
///
/// So there are now <b>three links</b> in the chain, and a database is carried along it one link at
/// a time: legacy history -> <c>adopt-baseline.sql</c> -> Baseline-1 -> Phase 15 ->
/// <c>adopt-baseline-2.sql</c> -> Baseline-2 -> Phase 16 -> <c>adopt-baseline-3.sql</c> ->
/// Baseline-3, which is the only migration in the assembly. Each link keeps its own pair of
/// artefacts forever, because together they are the only path from an old database to the current
/// one. These tests are what keeps every squash honest:
///
/// <list type="bullet">
///   <item>the folder must stay small, or the same OOM comes back one migration at a time;</item>
///   <item>the three deploy artefacts (<c>deploy/legacy-migration-ids.txt</c>,
///   <c>deploy/migrate-legacy-idempotent.sql</c>, <c>deploy/adopt-baseline.sql</c>) must agree with
///   each other and with the migrations assembly, because the adoption script's constants are the
///   only bridge between an old database and the new history;</item>
///   <item>on a real Postgres, a database built from the baseline must have exactly the schema the
///   188 legacy migrations produce, and the adoption script must carry an existing database over
///   without touching one that is behind.</item>
/// </list>
/// See <c>docs/backend/Shared/migrations.md</c>.
/// </summary>
public class MigrationBaselineTests
{
    /// <summary>The only migration in the assembly: everything before it has been squashed into it.</summary>
    private const string BaselineId = "20261026171859_Baseline9";

    /// <summary>
    /// Link 5, retired by HIS-229: Baseline-4 and the six migrations after it.
    ///
    /// <para>
    /// <b>Back to the ordinary shape after link 4.</b> This is a contiguous run starting at the
    /// previous baseline, so it carries the assertions links 1-3 make and not link 4-s two exceptions.
    /// It also fixes nothing: no schema changed and no defect was closed. It ran because the folder
    /// reached <b>455,205 lines across 15 files</b>, 75.9 % of the compile budget, and one more
    /// migration would have taken it past <see cref="SquashDueFolderLines"/>. The guard fired and this
    /// is the response -- which is the whole argument for having a scheduled trigger rather than only
    /// a hard cap.
    /// </para>
    /// </summary>
    private const string Baseline4Id = "20260923204326_Baseline4";
    private const string LastLink5Id = "20260925003458_JournalEntrySourceReferenceUnique";
    private const int Link5MigrationCount = 7;

    /// <summary>
    /// Link 6: Baseline-5 and the seven migrations after it.
    ///
    /// <para>
    /// A contiguous run from the previous baseline, so it carries link 5's assertions. It was due on
    /// both counts at once: PR #94 took the folder to <b>912,027 lines across 34 files</b>, past
    /// <see cref="SquashDueFolderLines"/> and the compile budget. The last id it retires,
    /// <c>BillingFinancialCoreDomainModel</c>, is the one migration that replaced PR #94's nine
    /// mis-dated ones -- those re-created <c>SalesReturns</c> on top of main's and could not apply to a
    /// production database -- so on an existing database this link is where that billing schema lands.
    /// </para>
    /// </summary>
    private const string Baseline5Id = "20260925083141_Baseline5";
    private const string LastLink6Id = "20261004140236_BillingFinancialCoreDomainModel";
    private const int Link6MigrationCount = 8;

    /// <summary>
    /// Link 7: Baseline-6 and the nine migrations after it.
    ///
    /// <para>
    /// The routine kind, carrying link 6's assertions one link further on. PR #130 took the folder to
    /// <b>689,025 lines across 22 files</b>, past <see cref="SquashDueFolderLines"/> and the compile
    /// budget. No schema change and no defect fixed.
    /// </para>
    /// </summary>
    private const string Baseline6Id = "20261004141324_Baseline6";
    private const string LastLink7Id = "20261005185800_NotificationMessageKeys";
    private const int Link7MigrationCount = 10;

    /// <summary>
    /// Link 8: Baseline-7 and the seven migrations after it.
    ///
    /// <para>
    /// The routine kind, carrying link 7's assertions one link further on. The rehabilitation outcome
    /// measures took the folder to <b>582,494 lines across 18 files</b>, past <see cref="SquashDueFolderLines"/>
    /// and one migration short of the compile budget. No schema change and no defect fixed.
    /// </para>
    /// </summary>
    private const string Baseline7Id = "20261006074411_Baseline7";
    private const string LastLink8Id = "20261023043423_RehabOutcomeMeasures";
    private const int Link8MigrationCount = 8;

    /// <summary>
    /// Link 9: Baseline-8 and the seven migrations after it.
    ///
    /// <para>
    /// The routine kind, carrying link 8's assertions one link further on. The physiotherapy assessment took
    /// the folder past <see cref="SquashDueFolderLines"/>. No schema change and no defect fixed.
    /// </para>
    /// </summary>
    private const string Baseline8Id = "20261023053244_Baseline8";
    private const string LastLink9Id = "20261026171632_PhysiotherapyAssessmentRecords";
    private const int Link9MigrationCount = 8;

    /// <summary>
    /// The figure the standing rule already names as "squash again" (HIS-135), asserted rather than
    /// remembered (HIS-173).
    ///
    /// <para>
    /// The controller asked whether this should fail or merely warn as the folder approaches the cap.
    /// <b>It fails</b>, and the reason is this project's own history: a signal nobody has to act on is
    /// exactly what sat unnoticed behind a narrow <c>--filter</c> for <b>thirty tasks</b> (HIS-134).
    /// </para>
    ///
    /// <para>
    /// <b>500,000 introduces no new number</b> -- it is the trigger the rule already states -- and the
    /// gap to the 600,000 cap is about two migrations at today's ~52,000 each. That is the point: one
    /// column took the folder from 80.7 % to 89.4 % in a single task, so a guard that only spoke at the
    /// cap would leave no room to schedule the squash rather than scramble it.
    /// </para>
    /// </summary>
    private const int SquashDueFolderLines = 500_000;

    /// <summary>
    /// Link 4, retired by HIS-173: Baseline-3, the seven migrations after it, and one dated BEFORE it.
    ///
    /// <para>
    /// <b>This link is not like the other three, and the difference is the defect it fixes.</b> Every
    /// earlier link retired a contiguous run starting at the previous baseline. This one also retires
    /// <see cref="MisdatedId"/> — dated 13 September, so it sorts <em>before</em> Baseline-3 — which
    /// <c>main</c> created while <c>inventory</c> squashed to Baseline-3 without it. EF applies
    /// migrations in id order, so on an empty database that one ran <b>first</b> and its opening
    /// <c>AddColumn</c> on <c>billing."PurchaseInvoices"</c> hit a schema Baseline-3 had not created
    /// yet: <b>a fresh database could not be built at all</b>, and <c>Program.cs</c> migrates on every
    /// boot. Folding it into Baseline-4 removes it as a separate, wrongly-ordered migration.
    /// </para>
    /// </summary>
    private const string Baseline3Id = "20260922175616_Baseline3";
    private const string LastLink4Id = "20260923201035_OutboxDeadLettering";
    private const int Link4MigrationCount = 9;

    /// <summary>The one that sorted in the wrong place. Named so the assertions below can say why.</summary>
    private const string MisdatedId = "20260913234330_AddPurchaseInvoiceGoodsReceiptLink";

    /// <summary>Link 3, retired by HIS-141: Baseline-2 and the eleven Phase 16 migrations after it.</summary>
    private const string Baseline2Id = "20260922012142_Baseline2";
    private const string LastPhase16Id = "20260922165600_AddPatientLeaflets";
    private const int Phase16MigrationCount = 12;

    /// <summary>Link 2, retired by HIS-134: Baseline-1 and Phase 15's 29 migrations.</summary>
    private const string PreviousBaselineId = "20260920173243_Baseline";
    private const string LastRetiredId = "20260921212914_AddPharmacyBreakGlass";
    private const int RetiredMigrationCount = 30;

    /// <summary>Link 1, retired by HIS-060: the 188 migrations that predate Baseline-1.</summary>
    private const string LastLegacyId = "20260914202859_AddUserUiPreferences";
    private const int LegacyMigrationCount = 188;

    /// <summary>
    /// The budget protects the compiler, and it is derived from three measured numbers rather than
    /// chosen for being round (HIS-135, deciding the question HIS-134 escalated):
    ///
    /// <list type="number">
    ///   <item><b>4.06 M lines</b> — where this actually broke. 188 migrations put Roslyn past 3 GB
    ///   and the production box OOM-killed <c>csc</c> on every deploy (HIS-060). That is the ceiling;
    ///   everything else is margin.</item>
    ///   <item><b>~49 k lines per migration</b> — measured, not estimated: HIS-105's migration cost
    ///   48,989 (48,880 of it the Designer file, which is a full copy of the model, plus 109 of
    ///   actual schema change). It grows as the model grows.</item>
    ///   <item><b>~8 migrations of headroom</b> — 600,000 less the 183,653 the folder holds after
    ///   HIS-105, divided by that cost. Fewer later, since each Designer copy is bigger than the
    ///   last.</item>
    /// </list>
    ///
    /// 600,000 sits <b>6.8× below</b> the point where the compiler died, so it is a real margin, and
    /// it makes a squash routine maintenance roughly twice a year instead of an incident every second
    /// task. 200,000 meant a comfortable year when the baseline was 117 k and a migration cost ~2 k;
    /// at ~49 k it meant <em>one</em>, and a guard that fires that often is one people learn to
    /// silence — which is precisely how the last one sat failing, unrun behind a narrow filter, for
    /// thirty tasks (HIS-134).
    ///
    /// When this trips it means "time for a routine squash", not "something is broken". The recipe is
    /// in <c>docs/backend/Shared/migrations.md</c> and has been run twice. Raising the number again
    /// without re-deriving it from the ceiling above is the one response that throws the protection
    /// away.
    /// </summary>
    private const int MaxMigrationsFolderLines = 600_000;

    private static readonly Regex MigrationId = new(@"^\d{14}_\w+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static string BackendRoot { get; } = FindBackendRoot();

    private static string MigrationsDirectory => Path.Combine(BackendRoot, "src", "Infrastructure", "GreenLand.Persistence", "Migrations");

    private static string DeployDirectory => Path.Combine(BackendRoot, "deploy");

    private static string LegacyScriptPath => Path.Combine(DeployDirectory, "migrate-legacy-idempotent.sql");

    private static string AdoptScriptPath => Path.Combine(DeployDirectory, "adopt-baseline.sql");

    private static string LegacyIdsPath => Path.Combine(DeployDirectory, "legacy-migration-ids.txt");

    private static string RetiredScriptPath => Path.Combine(DeployDirectory, "migrate-baseline-1-idempotent.sql");

    private static string AdoptBaseline2Path => Path.Combine(DeployDirectory, "adopt-baseline-2.sql");

    private static string RetiredIdsPath => Path.Combine(DeployDirectory, "baseline-1-migration-ids.txt");

    private static string Phase16ScriptPath => Path.Combine(DeployDirectory, "migrate-baseline-2-idempotent.sql");

    private static string AdoptBaseline3Path => Path.Combine(DeployDirectory, "adopt-baseline-3.sql");

    private static string Phase16IdsPath => Path.Combine(DeployDirectory, "baseline-2-migration-ids.txt");

    private static string Link4ScriptPath => Path.Combine(DeployDirectory, "migrate-baseline-3-idempotent.sql");

    private static string AdoptBaseline4Path => Path.Combine(DeployDirectory, "adopt-baseline-4.sql");

    private static string Link4IdsPath => Path.Combine(DeployDirectory, "baseline-3-migration-ids.txt");

    private static string Link5ScriptPath => Path.Combine(DeployDirectory, "migrate-baseline-4-idempotent.sql");

    private static string AdoptBaseline5Path => Path.Combine(DeployDirectory, "adopt-baseline-5.sql");

    private static string Link5IdsPath => Path.Combine(DeployDirectory, "baseline-4-migration-ids.txt");

    private static string Link6ScriptPath => Path.Combine(DeployDirectory, "migrate-baseline-5-idempotent.sql");

    private static string AdoptBaseline6Path => Path.Combine(DeployDirectory, "adopt-baseline-6.sql");

    private static string Link6IdsPath => Path.Combine(DeployDirectory, "baseline-5-migration-ids.txt");

    private static string Link7ScriptPath => Path.Combine(DeployDirectory, "migrate-baseline-6-idempotent.sql");

    private static string AdoptBaseline7Path => Path.Combine(DeployDirectory, "adopt-baseline-7.sql");

    private static string Link7IdsPath => Path.Combine(DeployDirectory, "baseline-6-migration-ids.txt");

    private static string Link8ScriptPath => Path.Combine(DeployDirectory, "migrate-baseline-7-idempotent.sql");

    private static string AdoptBaseline8Path => Path.Combine(DeployDirectory, "adopt-baseline-8.sql");

    private static string Link8IdsPath => Path.Combine(DeployDirectory, "baseline-7-migration-ids.txt");

    private static string Link9ScriptPath => Path.Combine(DeployDirectory, "migrate-baseline-8-idempotent.sql");

    private static string AdoptBaseline9Path => Path.Combine(DeployDirectory, "adopt-baseline-9.sql");

    private static string Link9IdsPath => Path.Combine(DeployDirectory, "baseline-8-migration-ids.txt");

    [Fact]
    public void MigrationsFolder_StaysUnderTheLineBudget()
    {
        var files = Directory.GetFiles(MigrationsDirectory, "*.cs");
        var lines = files.Sum(f => File.ReadLines(f).Count());

        Assert.True(
            lines < MaxMigrationsFolderLines,
            $"src/Infrastructure/GreenLand.Persistence/Migrations holds {lines:N0} lines across {files.Length} files; "
            + $"the budget is {MaxMigrationsFolderLines:N0}. Every migration's Designer file is a full copy of the model, "
            + "and 188 of them put csc past 3 GB (HIS-060). This is a routine squash becoming due, not a fault: "
            + "the budget is ~8 migrations' worth and sits 6.8x below that compile ceiling (HIS-135). "
            + "Squash the history to a new baseline — see docs/backend/Shared/migrations.md.");
    }

    [Fact]
    public void MigrationsAssembly_StartsAtTheBaseline_AndContainsNoLegacyId()
    {
        var migrations = MigrationsInAssembly();

        Assert.NotEmpty(migrations);
        Assert.Equal(BaselineId, migrations[0]);
        Assert.All(migrations, id => Assert.Matches(MigrationId, id));

        // Neither link's retired ids may come back. Restoring one "for reference" puts an id in the
        // assembly that no history table has, and brings the compile-memory problem straight back.
        Assert.Empty(migrations.Intersect(LegacyIds(), StringComparer.Ordinal));
        Assert.Empty(migrations.Intersect(RetiredIds(), StringComparer.Ordinal));
        Assert.Empty(migrations.Intersect(Phase16Ids(), StringComparer.Ordinal));
        Assert.Empty(migrations.Intersect(Link4Ids(), StringComparer.Ordinal));
        Assert.Empty(migrations.Intersect(Link5Ids(), StringComparer.Ordinal));
        Assert.Empty(migrations.Intersect(Link6Ids(), StringComparer.Ordinal));
        Assert.Empty(migrations.Intersect(Link7Ids(), StringComparer.Ordinal));
        Assert.Empty(migrations.Intersect(Link8Ids(), StringComparer.Ordinal));
        Assert.Empty(migrations.Intersect(Link9Ids(), StringComparer.Ordinal));
    }

    [Fact]
    public void LegacyIdList_IsTheOrderedHistory_EndingWhereTheAdoptScriptExpects()
    {
        var legacy = LegacyIds();

        Assert.Equal(LegacyMigrationCount, legacy.Count);
        Assert.Equal(LastLegacyId, legacy[^1]);
        Assert.Equal(legacy, legacy.OrderBy(id => id, StringComparer.Ordinal).ToList());
        Assert.Equal(legacy.Count, legacy.Distinct(StringComparer.Ordinal).Count());
        Assert.All(legacy, id => Assert.Matches(MigrationId, id));
        Assert.True(string.CompareOrdinal(legacy[^1], PreviousBaselineId) < 0, "every legacy id must sort before Baseline-1: adopt-baseline.sql deletes by that ordering");
    }

    /// <summary>
    /// Link 2's id list: Baseline-1 itself plus the 29 Phase 15 migrations that HIS-134 retired into
    /// Baseline-2. Baseline-1 is in the list because adopt-baseline-2.sql has to delete its history
    /// row too — a database that only ever reached Baseline-1 is the commonest one this carries.
    /// </summary>
    [Fact]
    public void RetiredIdList_IsTheOrderedHistory_EndingWhereTheSecondAdoptScriptExpects()
    {
        var retired = RetiredIds();

        Assert.Equal(RetiredMigrationCount, retired.Count);
        Assert.Equal(PreviousBaselineId, retired[0]);
        Assert.Equal(LastRetiredId, retired[^1]);
        Assert.Equal(retired, retired.OrderBy(id => id, StringComparer.Ordinal).ToList());
        Assert.Equal(retired.Count, retired.Distinct(StringComparer.Ordinal).Count());
        Assert.All(retired, id => Assert.Matches(MigrationId, id));
        Assert.True(string.CompareOrdinal(retired[^1], Baseline2Id) < 0, "every retired id must sort before Baseline-2: adopt-baseline-2.sql deletes by that ordering");

        // The links must not overlap, or one adopt script would delete another's rows early.
        Assert.Empty(retired.Intersect(LegacyIds(), StringComparer.Ordinal));
        Assert.True(string.CompareOrdinal(LastLegacyId, retired[0]) < 0, "link 1 must end before link 2 begins");
    }

    /// <summary>
    /// Link 3's id list: Baseline-2 itself plus the eleven Phase 16 migrations that HIS-141 retired
    /// into Baseline-3. Baseline-2 is in the list for the same reason Baseline-1 is in link 2's —
    /// <summary>
    /// The early warning, and it is a failing test rather than a printed note for the reason given on
    /// <see cref="SquashDueFolderLines"/>. <see cref="MigrationsFolder_StaysUnderTheLineBudget"/> is
    /// deliberately left exactly as it was -- this sits in front of it, it does not replace it.
    /// </summary>
    [Fact]
    public void MigrationsFolder_IsNotYetDueForARoutineSquash()
    {
        var files = Directory.GetFiles(MigrationsDirectory, "*.cs");
        var lines = files.Sum(f => File.ReadLines(f).Count());

        Assert.True(
            lines < SquashDueFolderLines,
            $"src/Infrastructure/GreenLand.Persistence/Migrations holds {lines:N0} lines across {files.Length} files, "
            + $"past the {SquashDueFolderLines:N0} at which the standing rule says to squash again. This is NOT a fault "
            + $"and nothing is broken yet -- the hard cap is {MaxMigrationsFolderLines:N0}, roughly two migrations away "
            + "at ~52,000 lines each. It is the signal to schedule the squash rather than discover it mid-task: "
            + "see docs/backend/Shared/migrations.md, which has the recipe and has been run four times.");
    }

    /// adopt-baseline-3.sql has to delete its history row too, and a database that only ever reached
    /// Baseline-2 is the commonest one this carries.
    /// </summary>
    [Fact]
    public void Phase16IdList_IsTheOrderedHistory_EndingWhereTheThirdAdoptScriptExpects()
    {
        var phase16 = Phase16Ids();

        Assert.Equal(Phase16MigrationCount, phase16.Count);
        Assert.Equal(Baseline2Id, phase16[0]);
        Assert.Equal(LastPhase16Id, phase16[^1]);
        Assert.Equal(phase16, phase16.OrderBy(id => id, StringComparer.Ordinal).ToList());
        Assert.Equal(phase16.Count, phase16.Distinct(StringComparer.Ordinal).Count());
        Assert.All(phase16, id => Assert.Matches(MigrationId, id));
        Assert.True(string.CompareOrdinal(phase16[^1], BaselineId) < 0, "every Phase 16 id must sort before Baseline-3: adopt-baseline-3.sql deletes by that ordering");

        Assert.Empty(phase16.Intersect(LegacyIds(), StringComparer.Ordinal));
        Assert.Empty(phase16.Intersect(RetiredIds(), StringComparer.Ordinal));
        Assert.True(string.CompareOrdinal(LastRetiredId, phase16[0]) < 0, "link 2 must end before link 3 begins");
    }

    [Fact]
    public void LegacyScript_InsertsEveryLegacyId_AndNotTheBaseline()
    {
        var script = File.ReadAllText(LegacyScriptPath);
        var inserted = Regex.Matches(script, @"VALUES \('(\d{14}_\w+)', '([^']+)'\)")
            .Select(m => (Id: m.Groups[1].Value, Version: m.Groups[2].Value))
            .ToList();

        Assert.Equal(LegacyIds(), inserted.Select(i => i.Id).ToList());
        Assert.DoesNotContain(BaselineId, script);
        Assert.DoesNotContain(PreviousBaselineId, script);
        Assert.Equal(LegacyMigrationCount, LegacyScriptSegments().Count);

        // After its header comment the script must open with the history table so a brand-new
        // database can take it too.
        var firstStatement = script.Split('\n').Select(l => l.TrimEnd('\r')).First(l => l.Length > 0 && !l.StartsWith("--", StringComparison.Ordinal));
        Assert.StartsWith("CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"", firstStatement, StringComparison.Ordinal);
    }

    [Fact]
    public void RetiredScript_InsertsEveryRetiredId_AndNotTheNewBaseline()
    {
        var script = File.ReadAllText(RetiredScriptPath);
        var inserted = Regex.Matches(script, @"VALUES \('(\d{14}_\w+)', '([^']+)'\)")
            .Select(m => m.Groups[1].Value)
            .ToList();

        Assert.Equal(RetiredIds(), inserted);
        Assert.DoesNotContain(Baseline2Id, script);
        Assert.Equal(RetiredMigrationCount, RetiredScriptSegments().Count);

        var firstStatement = script.Split('\n').Select(l => l.TrimEnd('\r'))
            .First(l => l.Length > 0 && !l.StartsWith("--", StringComparison.Ordinal));

        Assert.StartsWith("CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"", firstStatement, StringComparison.Ordinal);
    }

    /// <summary>
    /// Link 4's id list. <b>Two of its assertions are deliberately different from links 1–3's</b>, and
    /// the difference is the whole reason this link exists — see <see cref="MisdatedId"/>.
    /// </summary>
    [Fact]
    public void Link4IdList_IsTheOrderedHistory_EndingWhereTheFourthAdoptScriptExpects()
    {
        var link4 = Link4Ids();

        Assert.Equal(Link4MigrationCount, link4.Count);
        Assert.Equal(LastLink4Id, link4[^1]);
        Assert.Equal(link4, link4.OrderBy(id => id, StringComparer.Ordinal).ToList());
        Assert.Equal(link4.Count, link4.Distinct(StringComparer.Ordinal).Count());
        Assert.All(link4, id => Assert.Matches(MigrationId, id));
        Assert.True(string.CompareOrdinal(link4[^1], BaselineId) < 0, "every link 4 id must sort before Baseline-4: adopt-baseline-4.sql deletes by that ordering");

        // DIFFERENT FROM LINKS 1-3, AND THE POINT: this list does NOT start at the previous baseline.
        // It starts at the mis-dated migration, which is exactly what made a fresh database
        // unbuildable. Asserted rather than tolerated, so the anomaly is recorded where someone
        // extending the chain will read it.
        Assert.Equal(MisdatedId, link4[0]);
        Assert.Contains(Baseline3Id, link4);
        Assert.True(
            string.CompareOrdinal(MisdatedId, Baseline3Id) < 0,
            "the reason link 4 is shaped differently is that this id sorts before the baseline it followed");

        // ALSO DIFFERENT: "link 3 ends before link 4 begins" cannot hold here, because the mis-dated id
        // predates link 3's last. What must hold is that link 4 contains everything from Baseline-3
        // onwards, and that it does not re-retire anything an earlier link already took.
        Assert.Empty(link4.Intersect(LegacyIds(), StringComparer.Ordinal));
        Assert.Empty(link4.Intersect(RetiredIds(), StringComparer.Ordinal));
        Assert.Empty(link4.Intersect(Phase16Ids(), StringComparer.Ordinal));
    }

    [Fact]
    public void Link4Script_InsertsEveryLink4Id_AndNotTheNewBaseline()
    {
        var script = File.ReadAllText(Link4ScriptPath);
        var inserted = Regex.Matches(script, @"VALUES \('(\d{14}_\w+)', '([^']+)'\)")
            .Select(m => m.Groups[1].Value)
            .ToList();

        Assert.Equal(Link4Ids(), inserted);
        Assert.DoesNotContain(BaselineId, script);
        Assert.Equal(Link4MigrationCount, Link4ScriptSegments().Count);

        var firstStatement = script.Split('\n').Select(l => l.TrimEnd('\r'))
            .First(l => l.Length > 0 && !l.StartsWith("--", StringComparison.Ordinal));

        Assert.StartsWith("CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"", firstStatement, StringComparison.Ordinal);
    }

    /// <summary>
    /// Link 5's id list. Back to the shape links 1–3 have: a contiguous run that starts at the
    /// previous baseline. Link 4's two exceptions were about the mis-dated migration it retired, and
    /// nothing here is mis-dated, so copying link 4 rather than link 3 would have been the wrong model.
    /// </summary>
    [Fact]
    public void Link5IdList_IsTheOrderedHistory_EndingWhereTheFifthAdoptScriptExpects()
    {
        var link5 = Link5Ids();

        Assert.Equal(Link5MigrationCount, link5.Count);
        Assert.Equal(Baseline4Id, link5[0]);
        Assert.Equal(LastLink5Id, link5[^1]);
        Assert.Equal(link5, link5.OrderBy(id => id, StringComparer.Ordinal).ToList());
        Assert.Equal(link5.Count, link5.Distinct(StringComparer.Ordinal).Count());
        Assert.All(link5, id => Assert.Matches(MigrationId, id));
        Assert.True(string.CompareOrdinal(link5[^1], Baseline5Id) < 0, "every link 5 id must sort before Baseline-5: adopt-baseline-5.sql deletes by that ordering");

        // Link 4 ends where link 5 begins: link 4's last retired id is the one Baseline-4 replaced,
        // and Baseline-4 is the first thing link 5 retires.
        Assert.True(
            string.CompareOrdinal(Link4Ids()[^1], link5[0]) < 0,
            "link 4 must end before link 5 begins");

        Assert.Empty(link5.Intersect(LegacyIds(), StringComparer.Ordinal));
        Assert.Empty(link5.Intersect(RetiredIds(), StringComparer.Ordinal));
        Assert.Empty(link5.Intersect(Phase16Ids(), StringComparer.Ordinal));
        Assert.Empty(link5.Intersect(Link4Ids(), StringComparer.Ordinal));
    }

    [Fact]
    public void Link5Script_InsertsEveryLink5Id_AndNotTheNewBaseline()
    {
        var script = File.ReadAllText(Link5ScriptPath);
        var inserted = Regex.Matches(script, @"VALUES \('(\d{14}_\w+)', '([^']+)'\)")
            .Select(m => m.Groups[1].Value)
            .ToList();

        Assert.Equal(Link5Ids(), inserted);
        Assert.DoesNotContain(Baseline5Id, script);
        Assert.Equal(Link5MigrationCount, Link5ScriptSegments().Count);

        var firstStatement = script.Split('\n').Select(l => l.TrimEnd('\r'))
            .First(l => l.Length > 0 && !l.StartsWith("--", StringComparison.Ordinal));

        Assert.StartsWith("CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"", firstStatement, StringComparison.Ordinal);
    }

    [Fact]
    public void FifthAdoptScript_UsesTheSameConstants_AsTheAssemblyAndTheIdList()
    {
        var script = File.ReadAllText(AdoptBaseline5Path);

        Assert.Contains($"last_retired constant text := '{LastLink5Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"baseline     constant text := '{Baseline5Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"tool_version constant text := '{ProductInfo.GetVersion()}';", script, StringComparison.Ordinal);
    }

    /// <summary>Link 6's id list: the same contiguous shape as link 5, one link further on.</summary>
    [Fact]
    public void Link6IdList_IsTheOrderedHistory_EndingWhereTheSixthAdoptScriptExpects()
    {
        var link6 = Link6Ids();

        Assert.Equal(Link6MigrationCount, link6.Count);
        Assert.Equal(Baseline5Id, link6[0]);
        Assert.Equal(LastLink6Id, link6[^1]);
        Assert.Equal(link6, link6.OrderBy(id => id, StringComparer.Ordinal).ToList());
        Assert.Equal(link6.Count, link6.Distinct(StringComparer.Ordinal).Count());
        Assert.All(link6, id => Assert.Matches(MigrationId, id));
        Assert.True(string.CompareOrdinal(link6[^1], Baseline6Id) < 0, "every link 6 id must sort before Baseline-6: adopt-baseline-6.sql deletes by that ordering");

        // Link 5 ends where link 6 begins: link 5's last retired id is the one Baseline-5 replaced,
        // and Baseline-5 is the first thing link 6 retires.
        Assert.True(
            string.CompareOrdinal(Link5Ids()[^1], link6[0]) < 0,
            "link 5 must end before link 6 begins");

        Assert.Empty(link6.Intersect(LegacyIds(), StringComparer.Ordinal));
        Assert.Empty(link6.Intersect(RetiredIds(), StringComparer.Ordinal));
        Assert.Empty(link6.Intersect(Phase16Ids(), StringComparer.Ordinal));
        Assert.Empty(link6.Intersect(Link4Ids(), StringComparer.Ordinal));
        Assert.Empty(link6.Intersect(Link5Ids(), StringComparer.Ordinal));
    }

    [Fact]
    public void Link6Script_InsertsEveryLink6Id_AndNotTheNewBaseline()
    {
        var script = File.ReadAllText(Link6ScriptPath);
        var inserted = Regex.Matches(script, @"VALUES \('(\d{14}_\w+)', '([^']+)'\)")
            .Select(m => m.Groups[1].Value)
            .ToList();

        Assert.Equal(Link6Ids(), inserted);
        Assert.DoesNotContain(Baseline6Id, script);
        Assert.Equal(Link6MigrationCount, Link6ScriptSegments().Count);

        var firstStatement = script.Split('\n').Select(l => l.TrimEnd('\r'))
            .First(l => l.Length > 0 && !l.StartsWith("--", StringComparison.Ordinal));

        Assert.StartsWith("CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"", firstStatement, StringComparison.Ordinal);
    }

    [Fact]
    public void SixthAdoptScript_UsesTheSameConstants_AsTheAssemblyAndTheIdList()
    {
        var script = File.ReadAllText(AdoptBaseline6Path);

        Assert.Contains($"last_retired constant text := '{LastLink6Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"baseline     constant text := '{Baseline6Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"tool_version constant text := '{ProductInfo.GetVersion()}';", script, StringComparison.Ordinal);
    }

    /// <summary>Link 7's id list: the same contiguous shape as link 6, one link further on.</summary>
    [Fact]
    public void Link7IdList_IsTheOrderedHistory_EndingWhereTheSeventhAdoptScriptExpects()
    {
        var link7 = Link7Ids();

        Assert.Equal(Link7MigrationCount, link7.Count);
        Assert.Equal(Baseline6Id, link7[0]);
        Assert.Equal(LastLink7Id, link7[^1]);
        Assert.Equal(link7, link7.OrderBy(id => id, StringComparer.Ordinal).ToList());
        Assert.Equal(link7.Count, link7.Distinct(StringComparer.Ordinal).Count());
        Assert.All(link7, id => Assert.Matches(MigrationId, id));
        Assert.True(string.CompareOrdinal(link7[^1], Baseline7Id) < 0, "every link 7 id must sort before Baseline-7: adopt-baseline-7.sql deletes by that ordering");

        // Link 6 ends where link 7 begins: link 6's last retired id is the one Baseline-6 replaced,
        // and Baseline-6 is the first thing link 7 retires.
        Assert.True(
            string.CompareOrdinal(Link6Ids()[^1], link7[0]) < 0,
            "link 6 must end before link 7 begins");

        Assert.Empty(link7.Intersect(LegacyIds(), StringComparer.Ordinal));
        Assert.Empty(link7.Intersect(RetiredIds(), StringComparer.Ordinal));
        Assert.Empty(link7.Intersect(Phase16Ids(), StringComparer.Ordinal));
        Assert.Empty(link7.Intersect(Link4Ids(), StringComparer.Ordinal));
        Assert.Empty(link7.Intersect(Link5Ids(), StringComparer.Ordinal));
        Assert.Empty(link7.Intersect(Link6Ids(), StringComparer.Ordinal));
    }

    [Fact]
    public void Link7Script_InsertsEveryLink7Id_AndNotTheNewBaseline()
    {
        var script = File.ReadAllText(Link7ScriptPath);
        var inserted = Regex.Matches(script, @"VALUES \('(\d{14}_\w+)', '([^']+)'\)")
            .Select(m => m.Groups[1].Value)
            .ToList();

        Assert.Equal(Link7Ids(), inserted);
        Assert.DoesNotContain(Baseline7Id, script);
        Assert.Equal(Link7MigrationCount, Link7ScriptSegments().Count);

        var firstStatement = script.Split('\n').Select(l => l.TrimEnd('\r'))
            .First(l => l.Length > 0 && !l.StartsWith("--", StringComparison.Ordinal));

        Assert.StartsWith("CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"", firstStatement, StringComparison.Ordinal);
    }

    [Fact]
    public void SeventhAdoptScript_UsesTheSameConstants_AsTheAssemblyAndTheIdList()
    {
        var script = File.ReadAllText(AdoptBaseline7Path);

        Assert.Contains($"last_retired constant text := '{LastLink7Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"baseline     constant text := '{Baseline7Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"tool_version constant text := '{ProductInfo.GetVersion()}';", script, StringComparison.Ordinal);
    }

    /// <summary>Link 8's id list: the same contiguous shape as link 7, one link further on.</summary>
    [Fact]
    public void Link8IdList_IsTheOrderedHistory_EndingWhereTheEighthAdoptScriptExpects()
    {
        var link8 = Link8Ids();

        Assert.Equal(Link8MigrationCount, link8.Count);
        Assert.Equal(Baseline7Id, link8[0]);
        Assert.Equal(LastLink8Id, link8[^1]);
        Assert.Equal(link8, link8.OrderBy(id => id, StringComparer.Ordinal).ToList());
        Assert.Equal(link8.Count, link8.Distinct(StringComparer.Ordinal).Count());
        Assert.All(link8, id => Assert.Matches(MigrationId, id));
        Assert.True(string.CompareOrdinal(link8[^1], Baseline8Id) < 0, "every link 8 id must sort before Baseline-8: adopt-baseline-8.sql deletes by that ordering");

        // Link 7 ends where link 8 begins: link 7's last retired id is the one Baseline-7 replaced,
        // and Baseline-7 is the first thing link 8 retires.
        Assert.True(
            string.CompareOrdinal(Link7Ids()[^1], link8[0]) < 0,
            "link 7 must end before link 8 begins");

        Assert.Empty(link8.Intersect(LegacyIds(), StringComparer.Ordinal));
        Assert.Empty(link8.Intersect(RetiredIds(), StringComparer.Ordinal));
        Assert.Empty(link8.Intersect(Phase16Ids(), StringComparer.Ordinal));
        Assert.Empty(link8.Intersect(Link4Ids(), StringComparer.Ordinal));
        Assert.Empty(link8.Intersect(Link5Ids(), StringComparer.Ordinal));
        Assert.Empty(link8.Intersect(Link6Ids(), StringComparer.Ordinal));
        Assert.Empty(link8.Intersect(Link7Ids(), StringComparer.Ordinal));
    }

    [Fact]
    public void Link8Script_InsertsEveryLink8Id_AndNotTheNewBaseline()
    {
        var script = File.ReadAllText(Link8ScriptPath);
        var inserted = Regex.Matches(script, @"VALUES \('(\d{14}_\w+)', '([^']+)'\)")
            .Select(m => m.Groups[1].Value)
            .ToList();

        Assert.Equal(Link8Ids(), inserted);
        Assert.DoesNotContain(Baseline8Id, script);
        Assert.Equal(Link8MigrationCount, Link8ScriptSegments().Count);

        var firstStatement = script.Split('\n').Select(l => l.TrimEnd('\r'))
            .First(l => l.Length > 0 && !l.StartsWith("--", StringComparison.Ordinal));

        Assert.StartsWith("CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"", firstStatement, StringComparison.Ordinal);
    }

    [Fact]
    public void EighthAdoptScript_UsesTheSameConstants_AsTheAssemblyAndTheIdList()
    {
        var script = File.ReadAllText(AdoptBaseline8Path);

        Assert.Contains($"last_retired constant text := '{LastLink8Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"baseline     constant text := '{Baseline8Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"tool_version constant text := '{ProductInfo.GetVersion()}';", script, StringComparison.Ordinal);
    }

    /// <summary>Link 9's id list: the same contiguous shape as link 8, one link further on.</summary>
    [Fact]
    public void Link9IdList_IsTheOrderedHistory_EndingWhereTheNinthAdoptScriptExpects()
    {
        var link9 = Link9Ids();

        Assert.Equal(Link9MigrationCount, link9.Count);
        Assert.Equal(Baseline8Id, link9[0]);
        Assert.Equal(LastLink9Id, link9[^1]);
        Assert.Equal(link9, link9.OrderBy(id => id, StringComparer.Ordinal).ToList());
        Assert.Equal(link9.Count, link9.Distinct(StringComparer.Ordinal).Count());
        Assert.All(link9, id => Assert.Matches(MigrationId, id));
        Assert.True(string.CompareOrdinal(link9[^1], BaselineId) < 0, "every link 9 id must sort before Baseline-9: adopt-baseline-9.sql deletes by that ordering");

        // Link 8 ends where link 9 begins: link 8's last retired id is the one Baseline-8 replaced,
        // and Baseline-8 is the first thing link 9 retires.
        Assert.True(
            string.CompareOrdinal(Link8Ids()[^1], link9[0]) < 0,
            "link 8 must end before link 9 begins");

        Assert.Empty(link9.Intersect(LegacyIds(), StringComparer.Ordinal));
        Assert.Empty(link9.Intersect(RetiredIds(), StringComparer.Ordinal));
        Assert.Empty(link9.Intersect(Phase16Ids(), StringComparer.Ordinal));
        Assert.Empty(link9.Intersect(Link4Ids(), StringComparer.Ordinal));
        Assert.Empty(link9.Intersect(Link5Ids(), StringComparer.Ordinal));
        Assert.Empty(link9.Intersect(Link6Ids(), StringComparer.Ordinal));
        Assert.Empty(link9.Intersect(Link7Ids(), StringComparer.Ordinal));
        Assert.Empty(link9.Intersect(Link8Ids(), StringComparer.Ordinal));
    }

    [Fact]
    public void Link9Script_InsertsEveryLink9Id_AndNotTheNewBaseline()
    {
        var script = File.ReadAllText(Link9ScriptPath);
        var inserted = Regex.Matches(script, @"VALUES \('(\d{14}_\w+)', '([^']+)'\)")
            .Select(m => m.Groups[1].Value)
            .ToList();

        Assert.Equal(Link9Ids(), inserted);
        Assert.DoesNotContain(BaselineId, script);
        Assert.Equal(Link9MigrationCount, Link9ScriptSegments().Count);

        var firstStatement = script.Split('\n').Select(l => l.TrimEnd('\r'))
            .First(l => l.Length > 0 && !l.StartsWith("--", StringComparison.Ordinal));

        Assert.StartsWith("CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"", firstStatement, StringComparison.Ordinal);
    }

    [Fact]
    public void NinthAdoptScript_UsesTheSameConstants_AsTheAssemblyAndTheIdList()
    {
        var script = File.ReadAllText(AdoptBaseline9Path);

        Assert.Contains($"last_retired constant text := '{LastLink9Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"baseline     constant text := '{BaselineId}';", script, StringComparison.Ordinal);
        Assert.Contains($"tool_version constant text := '{ProductInfo.GetVersion()}';", script, StringComparison.Ordinal);
    }

    /// <summary>
    /// The six trigram indexes a generated baseline can never contain, asserted in the source rather
    /// than only in the Postgres schema diff (HIS-229).
    ///
    /// <para>
    /// <c>FreshDatabase_FromTheBaseline_HasTheSchema_TheLegacyMigrationsProduce</c> catches their
    /// omission, and it caught it once — six missing rows when HIS-134 forgot them. But that test is
    /// <c>[RequiresPostgresFact]</c>, so on a machine with no server it <b>skips</b> and the omission
    /// ships. This one needs no database: it reads the migration file. Cheap insurance on the single
    /// step of this routine that loses something silently.
    /// </para>
    /// </summary>
    [Fact]
    public void TheBaseline_CarriesTheTrigramIndexes_ThatAGeneratedBaselineCannotContain()
    {
        var baseline = File.ReadAllText(
            Directory.GetFiles(MigrationsDirectory, "*.cs")
                .Single(f => f.EndsWith($"{BaselineId}.cs", StringComparison.Ordinal)));

        string[] indexes =
        [
            "IX_MedicationConcepts_GenericNameEn_trgm",
            "IX_MedicationConcepts_GenericNameAr_trgm",
            "IX_MedicationConcepts_Code_trgm",
            "IX_MedicationSynonyms_Term_trgm",
            "IX_MedicationProducts_BrandNameEn_trgm",
            "IX_MedicationProducts_BrandNameAr_trgm",
        ];

        foreach (var index in indexes)
        {
            Assert.Contains($"CREATE INDEX IF NOT EXISTS \"{index}\"", baseline, StringComparison.Ordinal);
            Assert.Contains($"DROP INDEX IF EXISTS pharmacy.\"{index}\"", baseline, StringComparison.Ordinal);
        }

        Assert.Contains("gin_trgm_ops", baseline, StringComparison.Ordinal);
    }

    [Fact]
    public void Phase16Script_InsertsEveryPhase16Id_AndNotTheNewBaseline()
    {
        var script = File.ReadAllText(Phase16ScriptPath);
        var inserted = Regex.Matches(script, @"VALUES \('(\d{14}_\w+)', '([^']+)'\)")
            .Select(m => m.Groups[1].Value)
            .ToList();

        Assert.Equal(Phase16Ids(), inserted);
        Assert.DoesNotContain(BaselineId, script);
        Assert.Equal(Phase16MigrationCount, Phase16ScriptSegments().Count);

        var firstStatement = script.Split('\n').Select(l => l.TrimEnd('\r'))
            .First(l => l.Length > 0 && !l.StartsWith("--", StringComparison.Ordinal));

        Assert.StartsWith("CREATE TABLE IF NOT EXISTS \"__EFMigrationsHistory\"", firstStatement, StringComparison.Ordinal);
    }

    [Fact]
    public void AdoptScript_UsesTheSameConstants_AsTheAssemblyAndTheIdList()
    {
        var script = File.ReadAllText(AdoptScriptPath);

        Assert.Contains($"last_legacy  constant text := '{LastLegacyId}';", script, StringComparison.Ordinal);
        Assert.Contains($"baseline     constant text := '{PreviousBaselineId}';", script, StringComparison.Ordinal);
        Assert.Contains($"tool_version constant text := '{ProductInfo.GetVersion()}';", script, StringComparison.Ordinal);
    }

    [Fact]
    public void SecondAdoptScript_UsesTheSameConstants_AsTheAssemblyAndTheIdList()
    {
        var script = File.ReadAllText(AdoptBaseline2Path);

        Assert.Contains($"last_retired constant text := '{LastRetiredId}';", script, StringComparison.Ordinal);
        Assert.Contains($"baseline     constant text := '{Baseline2Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"tool_version constant text := '{ProductInfo.GetVersion()}';", script, StringComparison.Ordinal);
    }

    [Fact]
    public void ThirdAdoptScript_UsesTheSameConstants_AsTheAssemblyAndTheIdList()
    {
        var script = File.ReadAllText(AdoptBaseline3Path);

        Assert.Contains($"last_retired constant text := '{LastPhase16Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"baseline     constant text := '{Baseline3Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"tool_version constant text := '{ProductInfo.GetVersion()}';", script, StringComparison.Ordinal);
    }

    [Fact]
    public void FourthAdoptScript_UsesTheSameConstants_AsTheAssemblyAndTheIdList()
    {
        var script = File.ReadAllText(AdoptBaseline4Path);

        Assert.Contains($"last_retired constant text := '{LastLink4Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"baseline     constant text := '{Baseline4Id}';", script, StringComparison.Ordinal);
        Assert.Contains($"tool_version constant text := '{ProductInfo.GetVersion()}';", script, StringComparison.Ordinal);
    }

    [RequiresPostgresFact]
    public async Task FreshDatabase_FromTheBaseline_HasTheSchema_TheLegacyMigrationsProduce()
    {
        await using var fromBaseline = await TestDatabase.CreateAsync();
        await using var fromLegacy = await TestDatabase.CreateAsync();

        await using (var context = fromBaseline.CreateContext())
        {
            await context.Database.MigrateAsync();

            Assert.Empty(await context.Database.GetPendingMigrationsAsync());
            Assert.Equal(AllMigrations(), await context.Database.GetAppliedMigrationsAsync());
        }

        // The other database is built the long way round -- every legacy migration, then every
        // Phase 15 one, then every Phase 16 one -- so this compares what Baseline-3 creates against
        // what the 228 migrations it stands for actually did.
        await CarryAlongTheChainAsync(fromLegacy);

        Assert.Equal(new[] { BaselineId }, await fromLegacy.HistoryAsync());

        // The chain ends at the baseline; anything a later task added on top is applied the ordinary
        // way, and has to be, or the two schemas would differ by exactly those migrations.
        await using (var carried = fromLegacy.CreateContext())
        {
            await carried.Database.MigrateAsync();
            Assert.Equal(AllMigrations(), await carried.Database.GetAppliedMigrationsAsync());
        }

        var expected = await fromLegacy.SchemaAsync();
        var actual = await fromBaseline.SchemaAsync();

        // A legacy `AddColumn(nullable: false, defaultValue: x)` leaves a DEFAULT on the column so the
        // rows that already existed could be backfilled; the model never had a default, so the
        // baseline's CREATE TABLE has none. The application always writes those columns explicitly,
        // so only a constant literal may be missing that way — a function default (now(), gen_random_uuid())
        // would be a real model difference and still fails.
        var missing = expected.Except(actual, StringComparer.Ordinal)
            .Where(row => !(row.StartsWith("default:", StringComparison.Ordinal) && BackfillDefault.IsMatch(row)))
            .ToList();
        var extra = actual.Except(expected, StringComparer.Ordinal).ToList();

        Assert.True(
            missing.Count == 0 && extra.Count == 0,
            "Baseline-3 does not reproduce the schema the retired migrations produce."
            + $"{Environment.NewLine}Only in legacy ({missing.Count}):{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", missing.Take(40))}"
            + $"{Environment.NewLine}Only in baseline ({extra.Count}):{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", extra.Take(40))}");

        Assert.True(expected.Count > 1000, $"schema dump looks empty ({expected.Count} rows) — the comparison proves nothing");
    }

    [RequiresPostgresFact]
    public async Task AdoptScript_OnADatabaseAtTheLastLegacyMigration_LeavesOneHistoryRow_AndNothingPending()
    {
        await using var database = await TestDatabase.CreateAsync();

        await database.ExecuteAsync(LegacyScriptSegments());
        Assert.Equal(LegacyMigrationCount, (await database.HistoryAsync()).Count);

        // Link 1: the legacy rows become Baseline-1. On its own this is no longer "nothing pending",
        // because Baseline-1 is not in the assembly any more -- link 2 has to follow.
        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        Assert.Equal(new[] { PreviousBaselineId }, await database.HistoryAsync());

        // Link 2: Phase 15, then Baseline-2.
        await database.ExecuteAsync(RetiredScriptSegments());
        Assert.Equal(RetiredIds(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline2Path));
        Assert.Equal(new[] { Baseline2Id }, await database.HistoryAsync());

        // Link 3: Phase 16, then Baseline-3.
        await database.ExecuteAsync(Phase16ScriptSegments());
        Assert.Equal(Phase16Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline3Path));
        Assert.Equal(new[] { Baseline3Id }, await database.HistoryAsync());

        // Link 4 (HIS-173): Baseline-3 and the eight around it collapse into Baseline-4.
        await database.ExecuteAsync(Link4ScriptSegments());
        Assert.Equal(Link4Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline4Path));
        Assert.Equal(new[] { Baseline4Id }, await database.HistoryAsync());

        // Link 5 (HIS-229): Baseline-4 and the six after it collapse into Baseline-5.
        await database.ExecuteAsync(Link5ScriptSegments());
        Assert.Equal(Link5Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline5Path));
        Assert.Equal(new[] { Baseline5Id }, await database.HistoryAsync());

        // Link 6: Baseline-5 and the seven after it collapse into Baseline-6.
        await database.ExecuteAsync(Link6ScriptSegments());
        Assert.Equal(Link6Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline6Path));
        Assert.Equal(new[] { Baseline6Id }, await database.HistoryAsync());

        // Link 7: Baseline-6 and the nine after it collapse into Baseline-7.
        await database.ExecuteAsync(Link7ScriptSegments());
        Assert.Equal(Link7Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline7Path));
        Assert.Equal(new[] { Baseline7Id }, await database.HistoryAsync());

        // Link 8: Baseline-7 and the seven after it collapse into Baseline-8.
        await database.ExecuteAsync(Link8ScriptSegments());
        Assert.Equal(Link8Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline8Path));
        Assert.Equal(new[] { Baseline8Id }, await database.HistoryAsync());

        // Link 9: Baseline-8 and the seven after it collapse into Baseline-9.
        await database.ExecuteAsync(Link9ScriptSegments());
        Assert.Equal(Link9Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline9Path));
        Assert.Equal(new[] { BaselineId }, await database.HistoryAsync());

        // Idempotent: a second run of any adopt script is a no-op.
        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline2Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline3Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline4Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline5Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline6Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline7Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline8Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline9Path));
        Assert.Equal(new[] { BaselineId }, await database.HistoryAsync());

        await using var context = database.CreateContext();

        // Pending is whatever came after the baseline, and the point is that it is ONLY that: the
        // baseline's own CREATE TABLEs must not be queued again against a schema that has them.
        Assert.Equal(AllMigrations().Skip(1), await context.Database.GetPendingMigrationsAsync());

        await context.Database.MigrateAsync();
        Assert.Equal(AllMigrations(), await database.HistoryAsync());
    }

    /// <summary>
    /// The database this squash is actually for: one that stopped somewhere inside Phase 15. The
    /// second adopt script must refuse it until the idempotent script has caught it up, exactly as
    /// the first one refuses a half-migrated legacy database.
    /// </summary>
    [RequiresPostgresFact]
    public async Task SecondAdoptScript_OnADatabaseMidPhase15_DoesNothing_UntilTheRetiredScriptCatchesItUp()
    {
        await using var database = await TestDatabase.CreateAsync();
        var segments = RetiredScriptSegments();

        await database.ExecuteAsync(LegacyScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));

        // Two Phase 15 migrations short of the end.
        await database.ExecuteAsync(segments.Take(RetiredMigrationCount - 2));
        var behind = await database.HistoryAsync();
        Assert.Equal(RetiredMigrationCount - 2, behind.Count);
        Assert.DoesNotContain(LastRetiredId, behind);

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline2Path));
        Assert.Equal(behind, await database.HistoryAsync());

        // Caught up, then adopted.
        await database.ExecuteAsync(segments);
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline2Path));
        Assert.Equal(new[] { Baseline2Id }, await database.HistoryAsync());

        // And on to the current baseline, because Baseline-2 is not in the assembly any more.
        await database.ExecuteAsync(Phase16ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline3Path));
        await database.ExecuteAsync(Link4ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline4Path));
        await database.ExecuteAsync(Link5ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline5Path));
        await database.ExecuteAsync(Link6ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline6Path));
        await database.ExecuteAsync(Link7ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline7Path));
        await database.ExecuteAsync(Link8ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline8Path));
        await database.ExecuteAsync(Link9ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline9Path));
        Assert.Equal(new[] { BaselineId }, await database.HistoryAsync());

        await using var context = database.CreateContext();
        Assert.Equal(AllMigrations().Skip(1), await context.Database.GetPendingMigrationsAsync());
    }

    /// <summary>
    /// The database this squash exists for: one that stopped somewhere inside Phase 16 — which is
    /// every environment deployed while Phase 16 was being built. The third adopt script must refuse
    /// it until the idempotent script has caught it up, exactly as the two before it do.
    /// </summary>
    [RequiresPostgresFact]
    public async Task ThirdAdoptScript_OnADatabaseMidPhase16_DoesNothing_UntilThePhase16ScriptCatchesItUp()
    {
        await using var database = await TestDatabase.CreateAsync();
        var segments = Phase16ScriptSegments();

        await database.ExecuteAsync(LegacyScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        await database.ExecuteAsync(RetiredScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline2Path));

        // Two Phase 16 migrations short of the end.
        await database.ExecuteAsync(segments.Take(Phase16MigrationCount - 2));
        var behind = await database.HistoryAsync();
        Assert.Equal(Phase16MigrationCount - 2, behind.Count);
        Assert.DoesNotContain(LastPhase16Id, behind);

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline3Path));
        Assert.Equal(behind, await database.HistoryAsync());

        // Caught up, then adopted.
        await database.ExecuteAsync(segments);
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline3Path));
        Assert.Equal(new[] { Baseline3Id }, await database.HistoryAsync());

        // Link 4 (HIS-173): Baseline-3 and the eight around it collapse into Baseline-4.
        await database.ExecuteAsync(Link4ScriptSegments());
        Assert.Equal(Link4Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline4Path));
        Assert.Equal(new[] { Baseline4Id }, await database.HistoryAsync());

        // Link 5 (HIS-229): Baseline-4 and the six after it collapse into Baseline-5.
        await database.ExecuteAsync(Link5ScriptSegments());
        Assert.Equal(Link5Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline5Path));
        Assert.Equal(new[] { Baseline5Id }, await database.HistoryAsync());

        // Link 6: Baseline-5 and the seven after it collapse into Baseline-6.
        await database.ExecuteAsync(Link6ScriptSegments());
        Assert.Equal(Link6Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline6Path));
        Assert.Equal(new[] { Baseline6Id }, await database.HistoryAsync());

        // Link 7: Baseline-6 and the nine after it collapse into Baseline-7.
        await database.ExecuteAsync(Link7ScriptSegments());
        Assert.Equal(Link7Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline7Path));
        Assert.Equal(new[] { Baseline7Id }, await database.HistoryAsync());

        // Link 8: Baseline-7 and the seven after it collapse into Baseline-8.
        await database.ExecuteAsync(Link8ScriptSegments());
        Assert.Equal(Link8Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline8Path));
        Assert.Equal(new[] { Baseline8Id }, await database.HistoryAsync());

        // Link 9: Baseline-8 and the seven after it collapse into Baseline-9.
        await database.ExecuteAsync(Link9ScriptSegments());
        Assert.Equal(Link9Ids(), await database.HistoryAsync());

        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline9Path));
        Assert.Equal(new[] { BaselineId }, await database.HistoryAsync());

        await using var context = database.CreateContext();
        Assert.Equal(AllMigrations().Skip(1), await context.Database.GetPendingMigrationsAsync());
    }

    [RequiresPostgresFact]
    public async Task AdoptScript_OnADatabaseTwoMigrationsBehind_DoesNothing_UntilTheLegacyScriptCatchesItUp()
    {
        await using var database = await TestDatabase.CreateAsync();
        var segments = LegacyScriptSegments();

        await database.ExecuteAsync(segments.Take(LegacyMigrationCount - 2));
        var behind = await database.HistoryAsync();
        Assert.Equal(LegacyMigrationCount - 2, behind.Count);
        Assert.DoesNotContain(LastLegacyId, behind);

        // Two behind: the script must refuse to fake a complete history.
        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        Assert.Equal(behind, await database.HistoryAsync());

        // The deploy order: legacy script (catches up the last two) -> adopt -> EF sees only the baseline.
        await database.ExecuteAsync(segments);
        Assert.Equal(LegacyMigrationCount, (await database.HistoryAsync()).Count);

        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        Assert.Equal(new[] { PreviousBaselineId }, await database.HistoryAsync());

        await database.ExecuteAsync(RetiredScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline2Path));
        Assert.Equal(new[] { Baseline2Id }, await database.HistoryAsync());

        await database.ExecuteAsync(Phase16ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline3Path));
        await database.ExecuteAsync(Link4ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline4Path));
        await database.ExecuteAsync(Link5ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline5Path));
        await database.ExecuteAsync(Link6ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline6Path));
        await database.ExecuteAsync(Link7ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline7Path));
        await database.ExecuteAsync(Link8ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline8Path));
        await database.ExecuteAsync(Link9ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline9Path));
        Assert.Equal(new[] { BaselineId }, await database.HistoryAsync());

        await using var context = database.CreateContext();
        Assert.Equal(AllMigrations().Skip(1), await context.Database.GetPendingMigrationsAsync());
    }

    [RequiresPostgresFact]
    public async Task AdoptScript_OnAnEmptyDatabase_DoesNothing_AndTheBaselineAppliesNormally()
    {
        await using var database = await TestDatabase.CreateAsync();

        // Every link is a no-op on an empty history, which is what lets the deploy run all six
        // steps unconditionally without special-casing a new environment.
        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline2Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline3Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline4Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline5Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline6Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline7Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline8Path));
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline9Path));
        Assert.Null(await database.HistoryOrNullAsync());

        await using var context = database.CreateContext();
        await context.Database.MigrateAsync();

        Assert.Equal(AllMigrations(), await database.HistoryAsync());
    }

    /// <summary>
    /// Everything the assembly holds, in order. The baseline stopped being the only migration the
    /// moment a task added one after it (HIS-105 was the first), so "the history after a full
    /// migrate" is this and not the baseline alone. Asserting the baseline by itself over-fits to a
    /// repository that has just been squashed and breaks on the next ordinary piece of work.
    /// </summary>
    private static string[] AllMigrations() => MigrationsInAssembly().ToArray();

    private static IReadOnlyList<string> MigrationsInAssembly()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=unused")
            .Options;

        using var context = new ApplicationDbContext(options);

        return context.Database.GetMigrations().ToList();
    }

    private static List<string> LegacyIds() => IdsFrom(LegacyIdsPath);

    private static List<string> RetiredIds() => IdsFrom(RetiredIdsPath);

    private static List<string> Phase16Ids() => IdsFrom(Phase16IdsPath);

    private static List<string> Link4Ids() => IdsFrom(Link4IdsPath);

    private static List<string> Link5Ids() => IdsFrom(Link5IdsPath);

    private static List<string> Link6Ids() => IdsFrom(Link6IdsPath);

    private static List<string> Link7Ids() => IdsFrom(Link7IdsPath);

    private static List<string> Link8Ids() => IdsFrom(Link8IdsPath);

    private static List<string> Link9Ids() => IdsFrom(Link9IdsPath);

    private static List<string> IdsFrom(string path) =>
        File.ReadAllLines(path)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();

    /// <summary>
    /// The whole chain, as a deploy runs it: catch up the legacy history, adopt Baseline-1, catch up
    /// Phase 15, adopt Baseline-2, catch up Phase 16, adopt Baseline-3. Every step is a no-op on a
    /// database that is already past it, which is what makes it safe to run unconditionally — and
    /// each adopt script must run before the next link's idempotent script, because it is the row
    /// that script's first section is guarded on.
    /// </summary>
    private static async Task CarryAlongTheChainAsync(TestDatabase database)
    {
        await database.ExecuteAsync(LegacyScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptScriptPath));
        await database.ExecuteAsync(RetiredScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline2Path));
        await database.ExecuteAsync(Phase16ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline3Path));
        await database.ExecuteAsync(Link4ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline4Path));
        await database.ExecuteAsync(Link5ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline5Path));
        await database.ExecuteAsync(Link6ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline6Path));
        await database.ExecuteAsync(Link7ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline7Path));
        await database.ExecuteAsync(Link8ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline8Path));
        await database.ExecuteAsync(Link9ScriptSegments());
        await database.ExecuteAsync(File.ReadAllText(AdoptBaseline9Path));
    }

    /// <summary>
    /// The idempotent script as EF emits it for Npgsql: the history table, then one
    /// <c>START TRANSACTION … COMMIT;</c> block per migration. Splitting at the commits gives one
    /// segment per legacy migration, which is what "a database N migrations behind" is made of.
    /// </summary>
    private static List<string> Phase16ScriptSegments() => SegmentsOf(Phase16ScriptPath);

    private static List<string> Link4ScriptSegments() => SegmentsOf(Link4ScriptPath);

    private static List<string> Link5ScriptSegments() => SegmentsOf(Link5ScriptPath);

    private static List<string> Link6ScriptSegments() => SegmentsOf(Link6ScriptPath);

    private static List<string> Link7ScriptSegments() => SegmentsOf(Link7ScriptPath);

    private static List<string> Link8ScriptSegments() => SegmentsOf(Link8ScriptPath);

    private static List<string> Link9ScriptSegments() => SegmentsOf(Link9ScriptPath);

    private static List<string> RetiredScriptSegments() => SegmentsOf(RetiredScriptPath);

    private static List<string> LegacyScriptSegments() => SegmentsOf(LegacyScriptPath);

    private static List<string> SegmentsOf(string path)
    {
        var script = File.ReadAllText(path);
        var segments = Regex.Split(script, @"(?<=COMMIT;)\r?\n")
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();

        Assert.All(segments, s => Assert.EndsWith("COMMIT;", s, StringComparison.Ordinal));

        return segments;
    }

    private static readonly Regex BackfillDefault = new(
        @"^default:[^:]+:(?:true|false|-?\d+(?:\.\d+)?|'[^']*'::[a-z ]+)$",
        RegexOptions.CultureInvariant);

    private static string FindBackendRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "GreenLand.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("GreenLand.slnx not found above " + AppContext.BaseDirectory);
    }

    /// <summary>
    /// A brand-new, empty database — not a clone of <see cref="PostgresFixture"/>'s template, whose
    /// schema comes from <c>EnsureCreated</c> and would prove nothing about migrations. Named with
    /// the fixture's stamp so its stale-sweep can remove one a killed run leaves behind.
    /// </summary>
    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly string _name;

        private TestDatabase(string name) => _name = name;

        private static string AdminConnectionString => $"{PostgresFixture.ServerConnectionString};Database=postgres;Command Timeout=180";

        private string ConnectionString => $"{PostgresFixture.ServerConnectionString};Database={_name};Command Timeout=600;Maximum Pool Size=4";

        public static async Task<TestDatabase> CreateAsync()
        {
            var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            var name = $"greenland_test_{stamp}_baseline_{Guid.NewGuid():N}";

            await using var admin = new NpgsqlConnection(AdminConnectionString);
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", admin);
            await create.ExecuteNonQueryAsync();

            return new TestDatabase(name);
        }

        public ApplicationDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(ConnectionString).Options);

        public Task ExecuteAsync(string sql) => ExecuteAsync([sql]);

        /// <summary>
        /// Runs each script one statement at a time. Npgsql splits a multi-statement command at
        /// every top-level semicolon but does not know EF's <c>$EF$ … $EF$</c> dollar-quoted DO
        /// blocks, so it would cut them in the middle; <see cref="Statements"/> knows.
        /// </summary>
        public async Task ExecuteAsync(IEnumerable<string> scripts)
        {
            await using var connection = new NpgsqlConnection(ConnectionString);
            await connection.OpenAsync();

            foreach (var script in scripts)
            {
                foreach (var sql in Statements(script))
                {
                    await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 600 };
                    await command.ExecuteNonQueryAsync();
                }
            }
        }

        /// <summary>
        /// Splits at top-level semicolons only: not inside <c>'…'</c>, <c>"…"</c>, <c>$tag$…$tag$</c>
        /// or a <c>--</c> comment. Exactly what psql does with the same file.
        /// </summary>
        private static IEnumerable<string> Statements(string script)
        {
            var start = 0;

            for (var i = 0; i < script.Length; i++)
            {
                switch (script[i])
                {
                    case '\'':
                    case '"':
                        i = script.IndexOf(script[i], i + 1);
                        if (i < 0) throw new FormatException("unterminated quote in migration script");
                        break;

                    case '-' when i + 1 < script.Length && script[i + 1] == '-':
                        i = script.IndexOf('\n', i);
                        if (i < 0) i = script.Length;
                        break;

                    case '$':
                        var close = script.IndexOf('$', i + 1);
                        if (close < 0) break;
                        var tag = script[i..(close + 1)];
                        if (!Regex.IsMatch(tag, @"^\$\w*\$$")) break;
                        i = script.IndexOf(tag, close + 1, StringComparison.Ordinal);
                        if (i < 0) throw new FormatException($"unterminated dollar quote {tag} in migration script");
                        i += tag.Length - 1;
                        break;

                    case ';':
                        var statement = script[start..i].Trim();
                        if (statement.Length > 0) yield return statement;
                        start = i + 1;
                        break;
                }
            }

            var tail = script[start..].Trim();
            if (tail.Length > 0) yield return tail;
        }

        public async Task<List<string>> HistoryAsync() =>
            await HistoryOrNullAsync() ?? throw new InvalidOperationException("__EFMigrationsHistory does not exist");

        public async Task<List<string>?> HistoryOrNullAsync()
        {
            await using var connection = new NpgsqlConnection(ConnectionString);
            await connection.OpenAsync();

            await using (var exists = new NpgsqlCommand("SELECT to_regclass('\"__EFMigrationsHistory\"') IS NOT NULL", connection))
            {
                if (await exists.ExecuteScalarAsync() is not true)
                {
                    return null;
                }
            }

            var rows = new List<string>();
            await using var list = new NpgsqlCommand("SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\"", connection);
            await using var reader = await list.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                rows.Add(reader.GetString(0));
            }

            return rows;
        }

        /// <summary>
        /// Everything that defines the schema, one line per fact, order-independent: schemas,
        /// tables, columns (type, nullability, default, length/precision/scale — not ordinal
        /// position, which legitimately differs between "created whole" and "added over time"),
        /// constraints by definition, indexes by definition, sequences.
        /// </summary>
        public async Task<HashSet<string>> SchemaAsync()
        {
            const string sql = """
                SELECT 'schema:' || schema_name
                FROM information_schema.schemata
                WHERE schema_name NOT IN ('pg_catalog', 'information_schema', 'pg_toast')
                UNION ALL
                SELECT 'table:' || table_schema || '.' || table_name || ':' || table_type
                FROM information_schema.tables
                WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
                UNION ALL
                SELECT 'column:' || table_schema || '.' || table_name || '.' || column_name
                       || ':' || data_type || ':' || udt_name || ':' || is_nullable
                       || ':' || coalesce(character_maximum_length::text, '')
                       || ':' || coalesce(numeric_precision::text, '') || ':' || coalesce(numeric_scale::text, '')
                       || ':' || coalesce(datetime_precision::text, '')
                       || ':' || is_identity || ':' || coalesce(identity_generation, '')
                FROM information_schema.columns
                WHERE table_schema NOT IN ('pg_catalog', 'information_schema')
                UNION ALL
                SELECT 'default:' || table_schema || '.' || table_name || '.' || column_name || ':' || column_default
                FROM information_schema.columns
                WHERE table_schema NOT IN ('pg_catalog', 'information_schema') AND column_default IS NOT NULL
                UNION ALL
                SELECT 'constraint:' || n.nspname || '.' || c.relname || '.' || con.conname
                       || ':' || con.contype::text || ':' || pg_get_constraintdef(con.oid)
                FROM pg_constraint con
                JOIN pg_class c ON c.oid = con.conrelid
                JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname NOT IN ('pg_catalog', 'information_schema') AND con.contype <> 'n'
                UNION ALL
                SELECT 'index:' || schemaname || '.' || tablename || '.' || indexname || ':' || indexdef
                FROM pg_indexes
                WHERE schemaname NOT IN ('pg_catalog', 'information_schema')
                UNION ALL
                SELECT 'sequence:' || sequence_schema || '.' || sequence_name || ':' || data_type
                       || ':' || start_value || ':' || increment || ':' || minimum_value || ':' || maximum_value
                FROM information_schema.sequences
                """;

            await using var connection = new NpgsqlConnection(ConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 180 };
            await using var reader = await command.ExecuteReaderAsync();

            var rows = new HashSet<string>(StringComparer.Ordinal);

            while (await reader.ReadAsync())
            {
                rows.Add(reader.GetString(0));
            }

            return rows;
        }

        public async ValueTask DisposeAsync()
        {
            await using (var mine = new NpgsqlConnection(ConnectionString))
            {
                NpgsqlConnection.ClearPool(mine);
            }

            try
            {
                await using var admin = new NpgsqlConnection(AdminConnectionString);
                await admin.OpenAsync();
                await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_name}\" WITH (FORCE)", admin);
                await drop.ExecuteNonQueryAsync();
            }
            catch (NpgsqlException)
            {
                // Left for PostgresFixture's stale sweep (the name carries the stamp it looks for).
            }
        }
    }
}
