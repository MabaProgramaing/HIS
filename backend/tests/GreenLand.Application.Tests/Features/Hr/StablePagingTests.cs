using GreenLand.Application.Features.Hr.Committees.Queries.ListCommittees;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Tests.Features.Hr;

/// <summary>
/// Paging a list whose sort key repeats returns every row exactly once (HIS-208).
///
/// <para>
/// <b>The defect.</b> <c>ListCommittees</c> ordered by <c>c.Name</c> alone, and <c>Name</c> is not unique.
/// A page is <c>ORDER BY … OFFSET … LIMIT …</c>, and with a tied key the database may break the tie
/// differently on each request — so a row on a page boundary can come back twice, or never. Nothing errors;
/// the reader simply never sees a committee that exists.
/// </para>
///
/// <para>
/// <b>What this test can and cannot show.</b> It pages a set whose sort key is <i>entirely</i> tied, so the
/// ordering is decided by the tiebreaker alone: every row is returned exactly once, and the same request
/// twice returns the same page. It cannot force the non-deterministic ordering to actually misbehave —
/// SQLite is free to be accidentally stable, and so is PostgreSQL. The guard that holds the other ninety
/// endpoints is <c>PagedListOrderingCoverageTests</c>; this one demonstrates the behaviour the guard is
/// protecting.
/// </para>
/// </summary>
public class StablePagingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private const string SharedName = "Pharmacy and Therapeutics";

    public StablePagingTests()
    {
        // Five committees that a person would reasonably give the same name -- the ordinary case, not an
        // exotic one.
        for (var i = 0; i < 5; i++)
            _fixture.DbContext.Committees.Add(Committee.Create(SharedName, $"Charter {i}"));

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    private async Task<List<Guid>> PageAsync(int pageNumber, int pageSize)
    {
        var result = await new ListCommitteesQueryHandler(_fixture.DbContext)
            .Handle(new ListCommitteesQuery(null, pageNumber, pageSize), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);

        return result.Value.Items.Select(c => c.Id).ToList();
    }

    [Fact]
    public async Task PagingAListWhoseSortKeyIsTied_ReturnsEveryRowExactlyOnce()
    {
        var all = new List<Guid>();

        for (var page = 1; page <= 3; page++)
            all.AddRange(await PageAsync(page, 2));

        Assert.Equal(5, all.Count);
        Assert.Equal(5, all.Distinct().Count());

        var expected = _fixture.DbContext.Committees.Select(c => c.Id).OrderBy(id => id).ToList();
        Assert.Equal(expected, all.OrderBy(id => id).ToList());
    }

    [Fact]
    public async Task TheSameRequestTwice_ReturnsTheSamePage()
    {
        // The property a reader actually depends on: pressing "next" and then "back" shows what it showed.
        Assert.Equal(await PageAsync(2, 2), await PageAsync(2, 2));
    }

    [Fact]
    public async Task ConsecutivePagesDoNotOverlap()
    {
        var first = await PageAsync(1, 2);
        var second = await PageAsync(2, 2);

        Assert.Empty(first.Intersect(second));
    }

    public void Dispose() => _fixture.Dispose();
}
