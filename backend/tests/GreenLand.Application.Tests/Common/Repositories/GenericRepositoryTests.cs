using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Common.Repositories;

/// <summary>
/// The repository's one promise about identity: inside a unit of work there is one instance of an
/// aggregate. It used to hand back a detached copy from GetByIdAsync, so a handler that had already
/// touched the row through the context -- or a second command in the same scope -- held two copies,
/// and Update() on the copy threw because the tracker already had the other. Two inventory handlers
/// (CorrectTransactionReference, ReverseInventoryTransaction) were written around that.
/// </summary>
public class GenericRepositoryTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _manufacturerId;

    public GenericRepositoryTests()
    {
        var manufacturer = Manufacturer.Create("MFR-1", "Manufacturer One");
        _fixture.DbContext.Manufacturers.Add(manufacturer);
        _fixture.DbContext.SaveChanges();
        _manufacturerId = manufacturer.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsTheInstanceTheContextAlreadyTracks()
    {
        var viaContext = await _fixture.DbContext.Manufacturers.SingleAsync(m => m.Id == _manufacturerId);

        var viaRepository = await _fixture.UnitOfWork.Repository<Manufacturer>().GetByIdAsync(_manufacturerId);

        Assert.Same(viaContext, viaRepository);
        Assert.Single(_fixture.DbContext.ChangeTracker.Entries<Manufacturer>());
    }

    [Fact]
    public async Task ReadThenUpdate_TouchesOneInstance_AndPersists()
    {
        var repository = _fixture.UnitOfWork.Repository<Manufacturer>();

        // The shape that used to throw: something in this scope already holds the row, then a handler
        // reads it through the repository and calls Update on what it got back.
        await _fixture.DbContext.Manufacturers.SingleAsync(m => m.Id == _manufacturerId);
        var entity = await repository.GetByIdAsync(_manufacturerId);
        Assert.NotNull(entity);

        entity.Update("Manufacturer One (renamed)", null, null);
        repository.Update(entity);
        await _fixture.UnitOfWork.SaveChangesAsync();

        Assert.Single(_fixture.DbContext.ChangeTracker.Entries<Manufacturer>());
        _fixture.DbContext.ChangeTracker.Clear();
        Assert.Equal("Manufacturer One (renamed)", (await _fixture.DbContext.Manufacturers.SingleAsync(m => m.Id == _manufacturerId)).Name);
    }

    [Fact]
    public async Task TwoGetByIdCalls_InOneUnitOfWork_AreOneInstance()
    {
        var repository = _fixture.UnitOfWork.Repository<Manufacturer>();

        var first = await repository.GetByIdAsync(_manufacturerId);
        var second = await repository.GetByIdAsync(_manufacturerId);

        Assert.Same(first, second);
    }

    [Fact]
    public async Task GetByIdAsync_StillHidesASoftDeletedRow_EvenWhenTracked()
    {
        var tracked = await _fixture.DbContext.Manufacturers.SingleAsync(m => m.Id == _manufacturerId);
        tracked.IsDeleted = true;
        await _fixture.DbContext.SaveChangesAsync();
        // Still tracked after the save: the tracker must not resurrect what the query filter hides.
        Assert.Single(_fixture.DbContext.ChangeTracker.Entries<Manufacturer>());

        Assert.Null(await _fixture.UnitOfWork.Repository<Manufacturer>().GetByIdAsync(_manufacturerId));
        Assert.Same(tracked, await _fixture.UnitOfWork.Repository<Manufacturer>().GetByIdIncludingDeletedAsync(_manufacturerId));
    }

    public void Dispose() => _fixture.Dispose();
}
