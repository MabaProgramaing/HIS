using GreenLand.Application.Features.Emr.Assessments.Commands.UpdateAssessment;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Assessments;

public class UpdateAssessmentCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _assessmentId;

    public UpdateAssessmentCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var assessor = AppUser.Create("nurse.lina", "hash", PersonName.Create("Lina", "Saad"), ContactInfo.Create("lina@example.com"));
        _fixture.DbContext.AppUsers.Add(assessor);

        var assessment = Assessment.Create(patient.Id, "Fall Risk", "Unsteady gait", assessor.Id, DateTimeOffset.UtcNow);
        _fixture.DbContext.Assessments.Add(assessment);
        _assessmentId = assessment.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_UpdatesFindings()
    {
        var handler = new UpdateAssessmentCommandHandler(_fixture.UnitOfWork);

        var command = new UpdateAssessmentCommand(_assessmentId, 3, "Low Risk", "Steady gait after physical therapy", null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var assessment = await _fixture.DbContext.Assessments.FindAsync(_assessmentId);
        Assert.Equal(3, assessment!.Score);
        Assert.Equal("Low Risk", assessment.Interpretation);
    }

    [Fact]
    public async Task Handle_WithUnknownAssessment_FailsNotFound()
    {
        var handler = new UpdateAssessmentCommandHandler(_fixture.UnitOfWork);

        var command = new UpdateAssessmentCommand(Guid.NewGuid(), null, null, "Findings", null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Assessment.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
