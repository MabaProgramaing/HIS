using GreenLand.Application.Features.Emr.ImagingStudies.Commands.OrderImagingStudy;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.ImagingStudies;

public class OrderImagingStudyCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _providerId;

    public OrderImagingStudyCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var provider = AppUser.Create("dr.omar", "hash", PersonName.Create("Omar", "Nasser"), ContactInfo.Create("omar@example.com"));
        _fixture.DbContext.AppUsers.Add(provider);
        _providerId = provider.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_OrdersStudy()
    {
        var currentUser = new FakeCurrentUserService { UserId = _providerId };
        var handler = new OrderImagingStudyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser);

        var command = new OrderImagingStudyCommand(
            _patientId, ImagingModality.XRay, "Chest", Laterality.NotApplicable, "Cough", null, null, null, null, null, false, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var study = await _fixture.DbContext.ImagingStudies.FindAsync(result.Value);
        Assert.NotNull(study);
        Assert.Equal(ImagingStudyStatus.Ordered, study!.Status);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var currentUser = new FakeCurrentUserService { UserId = _providerId };
        var handler = new OrderImagingStudyCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser);

        var command = new OrderImagingStudyCommand(
            Guid.NewGuid(), ImagingModality.XRay, "Chest", Laterality.NotApplicable, "Cough", null, null, null, null, null, false, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
