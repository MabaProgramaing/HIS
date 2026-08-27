using GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.UpdateAnatomicalFindingStatus;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.AnatomicalFindings;

public class UpdateAnatomicalFindingStatusCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _findingId;

    public UpdateAnatomicalFindingStatusCommandHandlerTests()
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
    public async Task Handle_ResolvingWithDate_Succeeds()
    {
        var handler = new UpdateAnatomicalFindingStatusCommandHandler(_fixture.UnitOfWork);
        var resolutionDate = DateOnly.FromDateTime(DateTime.UtcNow);

        var result = await handler.Handle(
            new UpdateAnatomicalFindingStatusCommand(_findingId, FindingClinicalStatus.Resolved, resolutionDate), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var finding = await _fixture.DbContext.AnatomicalFindings.FindAsync(_findingId);
        Assert.Equal(FindingClinicalStatus.Resolved, finding!.ClinicalStatus);
    }

    [Fact]
    public async Task Handle_ResolvingWithoutDate_FailsValidation()
    {
        var handler = new UpdateAnatomicalFindingStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(
            new UpdateAnatomicalFindingStatusCommand(_findingId, FindingClinicalStatus.Resolved, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AnatomicalFinding.InvalidStatusChange", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithUnknownFinding_FailsNotFound()
    {
        var handler = new UpdateAnatomicalFindingStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(
            new UpdateAnatomicalFindingStatusCommand(Guid.NewGuid(), FindingClinicalStatus.Improving, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AnatomicalFinding.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
