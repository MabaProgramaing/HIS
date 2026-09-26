using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Reports.DTOs;
using GreenLand.Application.Features.Inventory.Reports.Queries.GetStockValuation;
using GreenLand.Application.Tests.TestDoubles;

namespace GreenLand.Application.Tests.Common.Behaviors;

/// <summary>
/// The shell's facility context reaches a query through the request's facilityId parameter, and
/// only fills a blank -- and the restriction behaviour that runs after it still has the last word,
/// so asking for a facility is never a way to see one you are not allowed to.
/// </summary>
public class RequestedFacilityBehaviorTests
{
    private sealed class StubAccessor(Guid? id) : IRequestedFacilityAccessor
    {
        public Guid? RequestedFacilityId => id;
    }

    private static Task<Result<StockValuationReportDto>> Ok(CancellationToken _) =>
        Task.FromResult(Result.Failure<StockValuationReportDto>(Error.Failure("Test.Stub", "the handler is not under test")));

    [Fact]
    public async Task FillsABlankFacilityFromTheRequest()
    {
        var asked = Guid.NewGuid();
        var query = new GetStockValuationQuery(null, null);

        await new RequestedFacilityBehavior<GetStockValuationQuery, Result<StockValuationReportDto>>(new StubAccessor(asked))
            .Handle(query, Ok, CancellationToken.None);

        Assert.Equal(asked, query.FacilityId);
    }

    [Fact]
    public async Task LeavesAFacilityTheQueryAlreadyNamesAlone()
    {
        var named = Guid.NewGuid();
        var query = new GetStockValuationQuery(null, null, FacilityId: named);

        await new RequestedFacilityBehavior<GetStockValuationQuery, Result<StockValuationReportDto>>(new StubAccessor(Guid.NewGuid()))
            .Handle(query, Ok, CancellationToken.None);

        Assert.Equal(named, query.FacilityId);
    }

    [Fact]
    public async Task ARestrictedCaller_StillEndsUpOnTheirOwnFacility()
    {
        var own = Guid.NewGuid();
        var query = new GetStockValuationQuery(null, null);
        var requested = new RequestedFacilityBehavior<GetStockValuationQuery, Result<StockValuationReportDto>>(new StubAccessor(Guid.NewGuid()));
        var scope = new FacilityScopeBehavior<GetStockValuationQuery, Result<StockValuationReportDto>>(
            new FakeCurrentUserFacilityScopeResolver { RestrictedFacilityId = own });

        // Same order as the pipeline: requested first, then the restriction.
        await requested.Handle(query, ct => scope.Handle(query, Ok, ct), CancellationToken.None);

        Assert.Equal(own, query.FacilityId);
    }
}
