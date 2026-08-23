using GreenLand.Application.Features.Emr.Problems.Commands.AddProblem;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Problems;

public class AddProblemCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _patientId;

    public AddProblemCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);
        _fixture.DbContext.SaveChanges();
        _patientId = patient.Id;
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_WithValidRequest_AddsProblem()
    {
        var handler = new AddProblemCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var command = new AddProblemCommand(
            _patientId, "Hypertension", ProblemChronicity.Chronic, ProblemCertainty.Confirmed,
            null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);

        var problem = await _fixture.DbContext.Problems.FindAsync(result.Value);
        Assert.NotNull(problem);
        Assert.Equal(ProblemStatus.Active, problem!.Status);
    }

    [Fact]
    public async Task Handle_WithUnknownPatient_FailsNotFound()
    {
        var handler = new AddProblemCommandHandler(_fixture.UnitOfWork, _fixture.DbContext);

        var command = new AddProblemCommand(
            Guid.NewGuid(), "Hypertension", ProblemChronicity.Chronic, ProblemCertainty.Confirmed,
            null, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
