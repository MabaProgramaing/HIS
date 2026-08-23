using GreenLand.Application.Features.Emr.WoundAssessments.Commands.RecordWoundAssessment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.WoundAssessments;

public class RecordWoundAssessmentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _nurseId;

    public RecordWoundAssessmentCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var nurse = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(nurse);
        _nurseId = nurse.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_RecordsAssessment()
    {
        var currentUser = new FakeCurrentUserService { UserId = _nurseId };
        var handler = new RecordWoundAssessmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new RecordWoundAssessmentCommand(
            _patientId, "Left heel, lateral aspect", "Pressure Injury", null, null, Laterality.Left, 2.5m, 1.5m, 0.3m, "Stage II", null, null, null, null, 3, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var assessment = await _fixture.DbContext.WoundAssessments.FindAsync(result.Value);
        Assert.NotNull(assessment);
        Assert.Equal(_nurseId, assessment!.AssessedBy);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var currentUser = new FakeCurrentUserService { UserId = _nurseId };
        var handler = new RecordWoundAssessmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new RecordWoundAssessmentCommand(
            Guid.NewGuid(), "Left heel", "Pressure Injury", null, null, Laterality.Left, null, null, null, null, null, null, null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
