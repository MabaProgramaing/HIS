using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GreenLand.Application.Tests.TestDoubles;

/// <summary>
/// Counts the SQL commands one operation actually sends (HIS-129), so a handler that quietly grows
/// from three round trips to thirty fails a test instead of a pager.
///
/// <para>
/// <b>Why an interceptor and not a log scrape.</b> EF's logger gives the same information, but only
/// as text a test would have to parse, and only if logging is configured. A
/// <see cref="DbCommandInterceptor"/> sits on the one seam every provider goes through, counts the
/// commands themselves, and can hand the offending SQL back when the bound trips -- which is the
/// difference between "expected at most 5, got 23" and knowing which twenty-three.
/// </para>
///
/// <para>
/// <b>Why it counts nothing until asked.</b> This is registered on the shared SQLite fixture that
/// nearly four hundred test files use. Recording every command for all of them would cost memory in
/// exchange for nothing, so the interceptor holds no state until a test opens a
/// <see cref="QueryCountScope"/>; outside a scope <see cref="Record"/> is a null check. One scope at
/// a time, because a nested second one would silently steal the first one's commands -- opening one
/// while another is open throws rather than producing a number nobody can trust.
/// </para>
///
/// <para>
/// <b>N+1 is what this is for.</b> A query-count bound is the only cheap, deterministic way to catch
/// one: a row count changes the query count, so the test says so. It measures round trips, not time.
/// Nothing here is a performance benchmark and no figure from it should be presented as one.
/// </para>
/// </summary>
public sealed class QueryCountInterceptor : DbCommandInterceptor
{
    private readonly Lock _gate = new();
    private QueryCountScope? _scope;

    /// <summary>
    /// Starts counting. Dispose it (or let <c>using</c> do it) to stop; assert inside the block.
    /// </summary>
    /// <param name="what">Named in the failure message, so a tripped bound says what was running.</param>
    public QueryCountScope Measure(string what)
    {
        lock (_gate)
        {
            if (_scope is not null)
            {
                throw new InvalidOperationException(
                    $"A query-count scope for '{_scope.What}' is already open. Two at once would split the "
                    + "commands between them and neither count would mean anything.");
            }

            return _scope = new QueryCountScope(this, what);
        }
    }

    internal void Release(QueryCountScope scope)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_scope, scope))
                _scope = null;
        }
    }

    private void Record(DbCommand command)
    {
        lock (_gate)
        {
            _scope?.Record(command.CommandText);
        }
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Record(command);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Record(command);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        Record(command);
        return base.ScalarExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        Record(command);
        return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        Record(command);
        return base.NonQueryExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Record(command);
        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }
}

/// <summary>One measured stretch of work, and the assertion over it.</summary>
public sealed class QueryCountScope : IDisposable
{
    private readonly QueryCountInterceptor _interceptor;
    private readonly List<string> _commands = [];

    internal QueryCountScope(QueryCountInterceptor interceptor, string what)
    {
        _interceptor = interceptor;
        What = what;
    }

    internal string What { get; }

    public int Count => _commands.Count;

    public IReadOnlyList<string> Commands => _commands;

    internal void Record(string sql) => _commands.Add(sql);

    /// <summary>
    /// Fails when the operation sent more commands than <paramref name="bound"/>, and prints every
    /// one it sent. The SQL is what makes the failure actionable: a bound that trips without it
    /// tells you a number changed, not which query to look at.
    /// </summary>
    public void AssertAtMost(int bound)
    {
        if (Count <= bound)
            return;

        var listed = string.Join(
            Environment.NewLine,
            _commands.Select((sql, index) => $"  {index + 1}. {Summarise(sql)}"));

        Assert.Fail(
            $"{What} sent {Count} SQL commands; the bound is {bound}." + Environment.NewLine
            + "Raising the bound is a decision, not a fix -- check for an N+1 first." + Environment.NewLine
            + listed);
    }

    /// <summary>
    /// One line per command: enough to recognise the query, not so much that twenty of them bury the
    /// failure. Whitespace collapsed because EF's SQL is generously formatted.
    /// </summary>
    private static string Summarise(string sql)
    {
        var flat = Regex.Replace(sql, @"\s+", " ").Trim();
        return flat.Length <= 240 ? flat : flat[..240] + " ...";
    }

    public void Dispose() => _interceptor.Release(this);
}
