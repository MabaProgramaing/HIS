using GreenLand.Application.Features.Emr.Problems.Commands.UpdateProblemStatus;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.ValueObjects;

namespace GreenLand.Application.Tests.Features.Emr.Problems;

public class UpdateProblemStatusCommandHandlerTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly Guid _problemId;

    public UpdateProblemStatusCommandHandlerTests()
    {
        var patient = Patient.Create(PersonName.Create("Amina", "Haddad"), new DateOnly(1990, 1, 1), BiologicalSex.Female);
        _fixture.DbContext.Patients.Add(patient);

        var problem = Problem.Create(patient.Id, "Flu", ProblemChronicity.Acute, ProblemCertainty.Confirmed);
        _fixture.DbContext.Problems.Add(problem);
        _problemId = problem.Id;

        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Handle_ResolvingWithDate_Succeeds()
    {
        var handler = new UpdateProblemStatusCommandHandler(_fixture.UnitOfWork);
        var resolvedDate = DateOnly.FromDateTime(DateTime.UtcNow);

        var result = await handler.Handle(new UpdateProblemStatusCommand(_problemId, ProblemStatus.Resolved, resolvedDate), CancellationToken.None);

        Assert.True(result.IsSuccess);

        var problem = await _fixture.DbContext.Problems.FindAsync(_problemId);
        Assert.Equal(ProblemStatus.Resolved, problem!.Status);
        Assert.Equal(resolvedDate, problem.ResolvedDate);
    }

    [Fact]
    public async Task Handle_ResolvingWithoutDate_FailsValidation()
    {
        var handler = new UpdateProblemStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new UpdateProblemStatusCommand(_problemId, ProblemStatus.Resolved, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Problem.InvalidStatusChange", result.FirstError.Code);
    }

    [Fact]
    public async Task Handle_WithUnknownProblem_FailsNotFound()
    {
        var handler = new UpdateProblemStatusCommandHandler(_fixture.UnitOfWork);

        var result = await handler.Handle(new UpdateProblemStatusCommand(Guid.NewGuid(), ProblemStatus.Inactive, null), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Problem.NotFound", result.FirstError.Code);
    }

    public void Dispose() => _fixture.Dispose();
}
