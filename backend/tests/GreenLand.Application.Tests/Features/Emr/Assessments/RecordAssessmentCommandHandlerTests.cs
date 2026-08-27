using GreenLand.Application.Features.Emr.Assessments.Commands.RecordAssessment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Assessments;

public class RecordAssessmentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;
    private readonly Guid _assessorId;

    public RecordAssessmentCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _patientId = patient.Id;

        var assessor = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(assessor);
        _assessorId = assessor.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_RecordsAssessment()
    {
        var currentUser = new FakeCurrentUserService { UserId = _assessorId };
        var handler = new RecordAssessmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new RecordAssessmentCommand(_patientId, "Fall Risk", "Unsteady gait", null, 8, "High Risk", null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var assessment = await _fixture.DbContext.Assessments.FindAsync(result.Value);
        Assert.NotNull(assessment);
        Assert.Equal("Fall Risk", assessment!.AssessmentType);
        Assert.Equal(_assessorId, assessment.AssessedBy);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var currentUser = new FakeCurrentUserService { UserId = _assessorId };
        var handler = new RecordAssessmentCommandHandler(_fixture.UnitOfWork, _fixture.DbContext, currentUser, new FakeDateTimeProvider());

        var command = new RecordAssessmentCommand(Guid.NewGuid(), "Fall Risk", "Unsteady gait", null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
