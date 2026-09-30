using GreenLand.Application.Features.Emr.AnatomicalFindings.Commands.RecordAnatomicalFinding;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;
using GreenLand.Persistence.Seed;

namespace GreenLand.Application.Tests.Features.Emr.AnatomicalFindings;

public class RecordAnatomicalFindingCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _kneeId;
    private readonly Guid _liverId;

    public RecordAnatomicalFindingCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var knee = AnatomicalStructure.Create("knee", "Knee", AnatomicalSystem.Musculoskeletal, AnatomicalRegion.LowerLimb, true);
        _fixture.DbContext.AnatomicalStructures.Add(knee);
        _kneeId = knee.Id;

        var liver = AnatomicalStructure.Create("liver", "Liver", AnatomicalSystem.Digestive, AnatomicalRegion.Abdomen, false);
        _fixture.DbContext.AnatomicalStructures.Add(liver);
        _liverId = liver.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_RecordsFinding()
    {
        var handler = new RecordAnatomicalFindingCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService());

        var command = new RecordAnatomicalFindingCommand(
            _patientId, _kneeId, Laterality.Right, FindingCategory.Injury, "ACL tear suspicion",
            "Severe pain after a fall", FindingSeverity.Severe, FindingVerificationStatus.Unconfirmed,
            null, null, null, null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var finding = await _fixture.DbContext.AnatomicalFindings.FindAsync(result.Value);
        Assert.NotNull(finding);
        Assert.Equal(FindingClinicalStatus.Active, finding!.ClinicalStatus);
    }

    [Fact]
    public async Task Handle_WithLateralityOnNonLateralStructure_FailsValidation()
    {
        var handler = new RecordAnatomicalFindingCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService());

        var command = new RecordAnatomicalFindingCommand(
            _patientId, _liverId, Laterality.Right, FindingCategory.Sign, "Cirrhotic changes",
            "Suspected cirrhosis on exam", FindingSeverity.Moderate, FindingVerificationStatus.Provisional,
            null, null, null, null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AnatomicalFinding.InvalidLaterality", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var handler = new RecordAnatomicalFindingCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService());

        var command = new RecordAnatomicalFindingCommand(
            Guid.NewGuid(), _kneeId, Laterality.Right, FindingCategory.Injury, "ACL tear suspicion",
            "Severe pain after a fall", FindingSeverity.Severe, FindingVerificationStatus.Unconfirmed,
            null, null, null, null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithUnknownStructure_FailsValidation()
    {
        var handler = new RecordAnatomicalFindingCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService());

        var command = new RecordAnatomicalFindingCommand(
            _patientId, Guid.NewGuid(), Laterality.Right, FindingCategory.Injury, "ACL tear suspicion",
            "Severe pain after a fall", FindingSeverity.Severe, FindingVerificationStatus.Unconfirmed,
            null, null, null, null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("AnatomicalFinding.InvalidStructure", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task Handle_WithInjuryMeasures_StoresPainSwellingAndRangeOfMotion()
    {
        await ClinicalReferenceSeeder.SeedAsync(_fixture.DbContext);
        var limited = _fixture.DbContext.ClinicalCatalogItems
            .First(i => i.Code == "MODERATE" && _fixture.DbContext.ClinicalCatalogs.Any(c => c.Id == i.CatalogId && c.Code == "range-of-motion"));
        var handler = new RecordAnatomicalFindingCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService());

        var command = new RecordAnatomicalFindingCommand(
            _patientId, _kneeId, Laterality.Left, FindingCategory.Injury, "Sprain",
            "Twisted the knee on stairs", FindingSeverity.Moderate, FindingVerificationStatus.Unconfirmed,
            null, null, null, null, null, null, null, null, null,
            PainScore: 6, Swelling: true, RangeOfMotionItemId: limited.Id);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var finding = await _fixture.DbContext.AnatomicalFindings.FindAsync(result.Value);
        Assert.Equal(6, finding!.PainScore);
        Assert.True(finding.Swelling);
        Assert.Equal(limited.Id, finding.RangeOfMotionItemId);
    }

    [Fact]
    public async Task Handle_WithRangeOfMotionFromAnotherCatalog_IsRejected()
    {
        await ClinicalReferenceSeeder.SeedAsync(_fixture.DbContext);
        var fracture = _fixture.DbContext.ClinicalCatalogItems.First(i => i.Code == "FRACTURE");
        var handler = new RecordAnatomicalFindingCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, new FakeCurrentUserService());

        var command = new RecordAnatomicalFindingCommand(
            _patientId, _kneeId, Laterality.Left, FindingCategory.Injury, "Sprain",
            "Twisted the knee on stairs", FindingSeverity.Moderate, FindingVerificationStatus.Unconfirmed,
            null, null, null, null, null, null, null, null, null,
            RangeOfMotionItemId: fracture.Id);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClinicalReference.InvalidItem", result.FirstError.Code);
    }
}
