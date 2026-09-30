using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.NumberingSequences.Commands.CreateNumberingSequence;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Common;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace GreenLand.Application.Tests.Features.Hr.NumberingSequences;

/// <summary>
/// "Only one active sequence per type per facility" is enforced by the database, not only by a pre-check
/// (HIS-239).
///
/// <para>
/// <b>What was written twice and was wrong both times.</b> <c>NumberingSequenceConfiguration</c> said a unique
/// index "cannot enforce" the rule because Postgres treats NULL <c>FacilityId</c> values as distinct, and
/// <c>CreateNumberingSequenceCommandHandler</c> repeated the claim, each citing the other. The premise is true
/// and the conclusion does not follow: <c>BudgetLineConfiguration</c>, four files away, states the same
/// subtlety and solves it with a pair of filtered unique indexes, and since PostgreSQL 15 a single index can
/// say <c>NULLS NOT DISTINCT</c> outright.
/// </para>
///
/// <para>
/// <b>Why the pre-check alone was not enough.</b> It reads, decides and writes in three steps with no lock and
/// no constraint underneath, so two concurrent callers both see no duplicate and both insert one. What that
/// costs is not a tidy-data complaint: <c>NumberingSequenceResolver</c> resolves with
/// <c>FirstOrDefaultAsync</c>, so with two rows present the number a new employee, requisition or payroll batch
/// receives depends on which row Postgres happens to return — and both rows then advance their own
/// <c>NextValue</c> independently, handing the same number out twice.
/// </para>
///
/// <para>
/// <b>Why every test here needs a real server.</b> Both mechanisms are PostgreSQL-only. SQLite has no
/// <c>NULLS NOT DISTINCT</c> and treats NULLs as distinct in a unique index with no way to say otherwise, so a
/// SQLite-backed test would insert the duplicate happily and report success — it would assert the defect rather
/// than the fix. The partial index, the window function in the merge statement and the plan check are all
/// equally unavailable there.
/// </para>
/// </summary>
public sealed class NumberingSequenceUniquenessTests(ITestOutputHelper output) : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();

    private Guid _facilityOneId;
    private Guid _facilityTwoId;

    public async Task InitializeAsync()
    {
        var organization = Organization.Create("ORG1", "GreenLand Health");
        var one = Facility.Create(organization.Id, "FAC1", "Main Hospital", FacilityType.Hospital);
        var two = Facility.Create(organization.Id, "FAC2", "Second Clinic", FacilityType.Clinic);

        _fixture.DbContext.AddRange(organization, one, two);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _facilityOneId = one.Id;
        _facilityTwoId = two.Id;
    }

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();

    private static CreateNumberingSequenceCommand Command(
        Guid? facilityId, NumberingSequenceType type, string prefix) => new(facilityId, type, prefix, 4, 1);

    private CreateNumberingSequenceCommandHandler Handler(IUnitOfWork? unitOfWork = null) =>
        new(unitOfWork ?? _fixture.UnitOfWork, _fixture.DbContext);

    /// <summary>
    /// A unit of work that runs one action in the window the defect lives in: after the handler's pre-check has
    /// passed, before its insert reaches the database. Deterministic on purpose — racing two real handlers with
    /// <c>Task.WhenAll</c> and hoping they interleave is how a concurrency test passes for the wrong reason.
    /// </summary>
    private sealed class UnitOfWorkThatLetsSomebodyElseCommitFirst(IUnitOfWork inner, Func<Task> competitor)
        : IUnitOfWork
    {
        private bool _done;

        public IGenericRepository<T> Repository<T>() where T : AuditableEntity => inner.Repository<T>();

        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (!_done)
            {
                _done = true;
                await competitor();
            }

            return await inner.SaveChangesAsync(cancellationToken);
        }

        public Task<TResult> ExecuteInTransactionAsync<TResult>(
            Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default)
            where TResult : Result => inner.ExecuteInTransactionAsync(operation, cancellationToken);
    }

    [RequiresPostgresFact]
    public async Task TwoRacingCreates_LeaveOneCompanyWideSequence_AndTheLoserIsToldWhy()
    {
        // The competitor is a genuinely separate database session -- two contexts on one connection would be
        // the same session and could not collide.
        var competitor = _fixture.CreateScope();

        var handler = Handler(new UnitOfWorkThatLetsSomebodyElseCommitFirst(
            _fixture.UnitOfWork,
            async () =>
            {
                competitor.DbContext.NumberingSequences.Add(
                    NumberingSequence.Create(null, NumberingSequenceType.EmployeeNumber, "EMP-", 4));

                await competitor.DbContext.SaveChangesAsync();
            }));

        var result = await handler.Handle(
            Command(null, NumberingSequenceType.EmployeeNumber, "DUP-"), CancellationToken.None);

        var rows = await competitor.DbContext.NumberingSequences
            .CountAsync(s => s.FacilityId == null && s.SequenceType == NumberingSequenceType.EmployeeNumber);

        output.WriteLine($"live rows for (EmployeeNumber, company-wide) after the race: {rows}");

        // Acceptance (a). Before the index this was 2, and nothing in the system reported it: the resolver then
        // picked whichever row Postgres returned first and both advanced their own NextValue.
        Assert.Equal(1, rows);

        // Acceptance (d). The pre-check cannot catch this one -- it had already passed -- so the answer has to
        // come from the database's refusal, translated to the SAME error the pre-check returns. A caller cannot
        // tell which of the two refused, and should not have to.
        Assert.True(result.IsFailure, "the second writer must be refused, not silently duplicated");
        Assert.Equal("NumberingSequence.AlreadyExists", result.FirstError.Code);
    }

    [RequiresPostgresFact]
    public async Task TheSequentialCase_IsStillAnsweredByTheHandlersOwnPreCheck()
    {
        // The pre-check is kept rather than replaced, and this is why: it answers the ordinary case with a
        // sentence naming company-wide-versus-facility, before any write is attempted. The index is the floor
        // under it, not its replacement.
        var first = await Handler().Handle(
            Command(null, NumberingSequenceType.PayrollBatchNumber, "BATCH-"), CancellationToken.None);

        Assert.True(first.IsSuccess);
        _fixture.DbContext.ChangeTracker.Clear();

        var second = await Handler().Handle(
            Command(null, NumberingSequenceType.PayrollBatchNumber, "BATCH2-"), CancellationToken.None);

        Assert.True(second.IsFailure);
        Assert.Equal("NumberingSequence.AlreadyExists", second.FirstError.Code);
        Assert.Contains("company-wide", second.FirstError.Message, StringComparison.Ordinal);
    }

    [RequiresPostgresFact]
    public async Task ACompanyWideSequenceAndEachFacilitysOwn_StillCoexist()
    {
        // The control that matters most, because an index that over-constrains would break the resolver's
        // entire reason for existing: it looks for a facility-specific sequence FIRST and falls back to the
        // company-wide one. All three rows below must be able to exist at once.
        foreach (var (facilityId, prefix) in new (Guid?, string)[]
                 { (null, "REQ-"), (_facilityOneId, "REQ1-"), (_facilityTwoId, "REQ2-") })
        {
            var result = await Handler().Handle(
                Command(facilityId, NumberingSequenceType.RequisitionNumber, prefix), CancellationToken.None);

            Assert.True(result.IsSuccess, $"facility {facilityId?.ToString() ?? "company-wide"} was refused");
            _fixture.DbContext.ChangeTracker.Clear();
        }

        Assert.Equal(3, await _fixture.DbContext.NumberingSequences
            .CountAsync(s => s.SequenceType == NumberingSequenceType.RequisitionNumber));

        // And a different type for the same facility is a different sequence, which is the other half of the
        // key: the index is on the pair, not on either column alone.
        var otherType = await Handler().Handle(
            Command(_facilityOneId, NumberingSequenceType.PayrollJournalBatchNumber, "JRNL1-"),
            CancellationToken.None);

        Assert.True(otherType.IsSuccess);
    }

    [RequiresPostgresFact]
    public async Task ASoftDeletedSequence_DoesNotBlockItsReplacement()
    {
        // Why the index is filtered on "IsDeleted" = false rather than left unfiltered. Every AuditableEntity
        // in this estate carries a global soft-delete query filter, so the handler's pre-check cannot see a
        // soft-deleted row. An unfiltered unique index CAN, and the two would then disagree: the handler would
        // find nothing, allow the create, and the database would refuse it -- a sequence that can never be
        // replaced once retired, with no way for a caller to find out why.
        var created = await Handler().Handle(
            Command(null, NumberingSequenceType.PayrollJournalBatchNumber, "JRNL-"), CancellationToken.None);

        Assert.True(created.IsSuccess);

        var retired = await _fixture.DbContext.NumberingSequences.SingleAsync(s => s.Id == created.Value);
        retired.IsDeleted = true;
        retired.DeletedAt = DateTimeOffset.UtcNow;
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var replacement = await Handler().Handle(
            Command(null, NumberingSequenceType.PayrollJournalBatchNumber, "JRNL2-"), CancellationToken.None);

        Assert.True(replacement.IsSuccess, "a retired sequence must not block its replacement forever");

        Assert.Equal(1, await _fixture.DbContext.NumberingSequences
            .CountAsync(s => s.FacilityId == null
                && s.SequenceType == NumberingSequenceType.PayrollJournalBatchNumber));

        Assert.Equal(2, await _fixture.DbContext.NumberingSequences.IgnoreQueryFilters()
            .CountAsync(s => s.FacilityId == null
                && s.SequenceType == NumberingSequenceType.PayrollJournalBatchNumber));
    }

    [RequiresPostgresFact]
    public async Task TheIndexIsReported_WithThePostgresAndProviderVersionsThatDecidedIt()
    {
        // Acceptance (b), and it is a measurement rather than a citation: the instruction was that both
        // preconditions be REPORTED, because another product compiling AreNullsDistinct(false) proves nothing
        // about what THIS provider emits against THIS server.
        var serverVersion = await Scalar("SELECT version()");

        var providerVersion = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => a.GetName().Name == "Npgsql.EntityFrameworkCore.PostgreSQL")
            ?.GetName().Version?.ToString() ?? "not loaded";

        var indexes = await Indexes();

        output.WriteLine($"server:   {serverVersion}");
        output.WriteLine($"provider: Npgsql.EntityFrameworkCore.PostgreSQL {providerVersion}");

        foreach (var index in indexes)
            output.WriteLine($"  {index}");

        var uniqueOnThePair = indexes.Where(i =>
            i.Contains("UNIQUE", StringComparison.Ordinal)
            && i.Contains("\"SequenceType\"", StringComparison.Ordinal)
            && i.Contains("\"FacilityId\"", StringComparison.Ordinal)).ToList();

        Assert.Single(uniqueOnThePair);

        // The precondition itself, read off the emitted DDL: the provider turned AreNullsDistinct(false) into
        // real SQL and the server accepted it. Either one failing would have sent this task to the
        // BudgetLineConfiguration pair of filtered indexes instead.
        Assert.Contains("NULLS NOT DISTINCT", uniqueOnThePair[0], StringComparison.Ordinal);

        // And the filter, which is what makes the index agree with the handler about which rows exist.
        Assert.Contains("IsDeleted", uniqueOnThePair[0], StringComparison.Ordinal);

        var major = int.Parse(
            serverVersion.Split(' ')[1].Split('.')[0], System.Globalization.CultureInfo.InvariantCulture);

        Assert.True(major >= 15, $"NULLS NOT DISTINCT needs PostgreSQL 15 or newer; this server is {major}.");
    }

    [RequiresPostgresFact]
    public async Task TheDeployPathWorksOnADatabaseThatAlreadyHasDuplicates()
    {
        // Acceptance (c)'s other half. Every database this runner can reach holds ZERO duplicate groups, so
        // asserting that count would prove only that a fresh database is clean. This instead makes a database
        // that HAS the problem and runs the migration's own statement against it -- the only way to find out
        // whether the deployment would survive, because once the index exists duplicates can no longer be
        // created to test with.
        var indexDefinition = (await Indexes()).Single(i =>
            i.Contains("NULLS NOT DISTINCT", StringComparison.Ordinal));

        var indexName = indexDefinition.Split(" ON ")[0].Split(' ').Last().Split('.').Last().Trim('"');

        await Execute($"DROP INDEX hr.\"{indexName}\"");

        foreach (var nextValue in new[] { 5, 41, 3 })
        {
            _fixture.DbContext.NumberingSequences.Add(NumberingSequence.Create(
                null, NumberingSequenceType.EmployeeNumber, $"EMP{nextValue}-", 4, nextValue));
        }

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var duplicateGroups = await Scalar(
            """
            SELECT count(*)::text FROM (
                SELECT 1 FROM hr."NumberingSequences" WHERE "IsDeleted" = false
                GROUP BY "SequenceType", "FacilityId" HAVING count(*) > 1) AS g
            """);

        output.WriteLine($"duplicate groups planted: {duplicateGroups}");
        Assert.Equal("1", duplicateGroups);

        await Execute(NumberingSequenceDuplicateMerge.Sql);

        var survivors = await _fixture.DbContext.NumberingSequences
            .Where(s => s.FacilityId == null && s.SequenceType == NumberingSequenceType.EmployeeNumber)
            .ToListAsync();

        // The survival rule, asserted rather than described: the highest NextValue stays, because it is the
        // high-water mark of numbers already issued and the columns those numbers land in are themselves
        // unique. Keeping a lower one would re-issue numbers that already exist.
        Assert.Single(survivors);
        Assert.Equal(41, survivors[0].NextValue);

        Assert.Equal(3, await _fixture.DbContext.NumberingSequences.IgnoreQueryFilters()
            .CountAsync(s => s.FacilityId == null && s.SequenceType == NumberingSequenceType.EmployeeNumber));

        // And the point of the whole statement: the index can now be created. Before the merge this throws.
        await Execute(indexDefinition);
    }

    [RequiresPostgresFact]
    public async Task TheResolversOwnQueryUsesTheIndex_SoNoSecondNonUniqueIndexIsNeeded()
    {
        // The question the block asked outright: with the plain non-unique index replaced by a filtered unique
        // one, is a separate index still needed for the query path? A partial index only serves a query whose
        // predicate Postgres can prove implies the index's filter -- and EF's global soft-delete filter emits
        // NOT "IsDeleted" while the index says "IsDeleted" = false. Whether the planner bridges those two is a
        // fact about Postgres, not something to assume in either direction, so it is measured here.
        var resolverQuery = _fixture.DbContext.NumberingSequences
            .Where(s => s.SequenceType == NumberingSequenceType.RequisitionNumber
                && s.FacilityId == null
                && s.IsActive)
            .ToQueryString();

        // Seq scans are off so the planner reveals whether it CAN use the index, not merely whether a
        // three-row table makes it worth using.
        await Execute("SET enable_seqscan = off");

        var plan = string.Join("\n", await Explain(resolverQuery));

        await Execute("SET enable_seqscan = on");

        output.WriteLine(resolverQuery);
        output.WriteLine(plan);

        Assert.Contains("Index Scan", plan, StringComparison.Ordinal);
    }

    private async Task<List<string>> Indexes() => await Rows(
        """
        SELECT indexdef FROM pg_indexes
        WHERE schemaname = 'hr' AND tablename = 'NumberingSequences' ORDER BY indexname
        """);

    private async Task<List<string>> Explain(string sql) => await Rows($"EXPLAIN {sql}");

    private async Task<string> Scalar(string sql) => (await Rows(sql))[0];

    private async Task Execute(string sql) => await Rows(sql);

    /// <summary>
    /// Raw ADO rather than <c>SqlQueryRaw</c>: <c>EXPLAIN</c> names its column <c>QUERY PLAN</c> and cannot be
    /// aliased, and <c>pg_indexes</c> is read here exactly as a DBA would read it.
    /// </summary>
    private async Task<List<string>> Rows(string sql)
    {
        var connection = _fixture.DbContext.Database.GetDbConnection();

        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync();

        var rows = new List<string>();

        while (await reader.ReadAsync())
            rows.Add(reader.GetValue(0)?.ToString() ?? string.Empty);

        return rows;
    }
}
