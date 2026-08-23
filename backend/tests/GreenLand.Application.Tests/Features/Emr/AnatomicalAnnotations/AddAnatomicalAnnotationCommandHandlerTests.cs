using GreenLand.Application.Features.Emr.AnatomicalAnnotations.Commands.AddAnatomicalAnnotation;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.AnatomicalAnnotations;

public class AddAnatomicalAnnotationCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _findingId;

    public AddAnatomicalAnnotationCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var knee = AnatomicalStructure.Create("knee", "Knee", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.LowerLimb, true);
        _fixture.DbContext.AnatomicalStructures.Add(knee);

        var finding = AnatomicalFinding.Create(
            patient.Id, knee.Id, Laterality.Right, FindingCategory.Injury, "ACL tear suspicion",
            "Severe pain after a fall", FindingSeverity.Severe, FindingVerificationStatus.Unconfirmed);
        _fixture.DbContext.AnatomicalFindings.Add(finding);
        _findingId = finding.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_AddsAnnotation()
    {
        var handler = new AddAnatomicalAnnotationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(
            new AddAnatomicalAnnotationCommand(_findingId, BodyMapView.AnteriorBody, 0.4m, 0.6m, "knee-right"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(await _fixture.DbContext.AnatomicalAnnotations.FindAsync(result.Value));
    }

    [Fact]
    public async Task Handle_WithUnknownFinding_FailsNotFound()
    {
        var handler = new AddAnatomicalAnnotationCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var result = await handler.Handle(
            new AddAnatomicalAnnotationCommand(Guid.NewGuid(), BodyMapView.AnteriorBody, 0.4m, 0.6m, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AnatomicalFinding.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
