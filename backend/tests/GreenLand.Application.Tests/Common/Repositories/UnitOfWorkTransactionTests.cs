using GreenLand.Application.Common.Models;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Common.Repositories;

/// <summary>
/// A command can trigger another command synchronously, in-process -- an integration event is
/// published from inside the first command's transaction and a handler reacts by sending a second
/// command, which TransactionBehavior wraps in its own ExecuteInTransactionAsync. The connection
/// does not support nested transactions; this used to throw "already in a transaction" and roll the
/// whole outer command back, so a goods receipt vanished the moment finance configured a GL account
/// map for it.
/// </summary>
public class UnitOfWorkTransactionTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private Task<Result> AddManufacturerAsync(string code, Result? outcome = null) =>
        Task.FromResult(AddManufacturer(code, outcome));

    private Result AddManufacturer(string code, Result? outcome)
    {
        _fixture.DbContext.Manufacturers.Add(Manufacturer.Create(code, code));
        _fixture.DbContext.SaveChanges();
        return outcome ?? Result.Success();
    }

    private async Task<HashSet<string>> CommittedCodesAsync()
    {
        _fixture.DbContext.ChangeTracker.Clear();
        return (await _fixture.DbContext.Manufacturers.Select(m => m.Code).ToListAsync()).ToHashSet();
    }

    [Fact]
    public async Task NestedTransaction_DoesNotThrow_AndBothWritesCommitWithTheOuter()
    {
        var result = await _fixture.UnitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await AddManufacturerAsync("OUTER");

            return await _fixture.UnitOfWork.ExecuteInTransactionAsync(
                _ => AddManufacturerAsync("INNER"), ct);
        });

        Assert.True(result.IsSuccess);
        Assert.Equal(new HashSet<string> { "OUTER", "INNER" }, await CommittedCodesAsync());
    }

    /// <summary>
    /// The outermost caller owns commit and rollback: an inner command that succeeds must not be
    /// able to survive the outer one failing.
    /// </summary>
    [Fact]
    public async Task OuterFailure_RollsBackAnInnerCommandThatSucceeded()
    {
        var result = await _fixture.UnitOfWork.ExecuteInTransactionAsync<Result>(async ct =>
        {
            await _fixture.UnitOfWork.ExecuteInTransactionAsync(_ => AddManufacturerAsync("INNER"), ct);

            return Result.Failure(Error.Failure("Outer.Failed", "The outer command failed."));
        });

        Assert.True(result.IsFailure);
        Assert.Empty(await CommittedCodesAsync());
    }

    [Fact]
    public async Task OuterException_RollsBackAnInnerCommandThatSucceeded()
    {
        // A distinct exception type: the pre-fix nested-transaction failure was also an
        // InvalidOperationException, so asserting on that type would pass whether or not it was fixed.
        await Assert.ThrowsAsync<OuterCommandException>(() =>
            _fixture.UnitOfWork.ExecuteInTransactionAsync<Result>(async ct =>
            {
                await _fixture.UnitOfWork.ExecuteInTransactionAsync(_ => AddManufacturerAsync("INNER"), ct);

                throw new OuterCommandException();
            }));

        Assert.Empty(await CommittedCodesAsync());
    }

    [Fact]
    public async Task NonNestedCall_StillCommitsAndRollsBackAsBefore()
    {
        var committed = await _fixture.UnitOfWork.ExecuteInTransactionAsync(_ => AddManufacturerAsync("KEPT"));
        var failed = await _fixture.UnitOfWork.ExecuteInTransactionAsync(
            _ => AddManufacturerAsync("DROPPED", Result.Failure(Error.Failure("X", "x"))));

        Assert.True(committed.IsSuccess);
        Assert.True(failed.IsFailure);
        Assert.Equal(new HashSet<string> { "KEPT" }, await CommittedCodesAsync());
    }

    private sealed class OuterCommandException : Exception;

    public void Dispose() => _fixture.Dispose();
}
