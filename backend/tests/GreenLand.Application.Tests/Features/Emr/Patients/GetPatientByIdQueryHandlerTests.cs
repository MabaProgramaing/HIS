using GreenLand.Application.Features.Emr.Patients.Queries.GetPatientById;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Patients;

public class GetPatientByIdQueryHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    [Fact]
    public async Task Handle_WithExistingPatient_ReturnsDto()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        var handler = new GetPatientByIdQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetPatientByIdQuery(patient.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Amina", result.Value.FirstName);
        Assert.Equal(patient.Mrn, result.Value.Mrn);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var handler = new GetPatientByIdQueryHandler(_fixture.DbContext);

        var result = await handler.Handle(new GetPatientByIdQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
