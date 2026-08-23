using GreenLand.Application.Features.Emr.Patients.Queries.SearchPatients;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class SearchPatientsQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public SearchPatientsQueryHandlerTests()
    {
        _fixture.DbContext.Patients.Add(Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female));
        _fixture.DbContext.Patients.Add(Patient.Create(PersonName.Create("Layla", "Salim"), new DateOnly(1988, 1, 1), BiologicalSex.Female));
        _fixture.DbContext.Patients.Add(Patient.Create(PersonName.Create("Omar", "Haddad"), new DateOnly(1975, 1, 1), BiologicalSex.Male));
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithNoSearch_ReturnsAllPatients()
    {
        var handler = new SearchPatientsQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new SearchPatientsQuery(null, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Items.Count);
    }

    [Fact]
    public async Task Handle_FiltersByLastName()
    {
        var handler = new SearchPatientsQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new SearchPatientsQuery("Haddad", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.All(result.Value.Items, p => Assert.Equal("Haddad", p.LastName));
    }

    [Fact]
    public async Task Handle_WithPageSizeSmallerThanResults_SetsHasMoreAndCursor()
    {
        var handler = new SearchPatientsQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new SearchPatientsQuery(null, null, PageSize: 2), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Items.Count);
        Assert.True(result.Value.HasMore);
        Assert.NotNull(result.Value.NextCursor);
    }

    public void Dispose() => _fixture.Dispose();
}
