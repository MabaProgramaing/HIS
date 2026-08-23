using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ProblemTests
{
    [Fact]
    public void Create_SetsStatusActive()
    {
        var problem = Problem.Create(Guid.NewGuid(), "Hypertension", ProblemChronicity.Chronic, ProblemCertainty.Confirmed);

        Assert.Equal(ProblemStatus.Active, problem.Status);
        Assert.Single(problem.DomainEvents);
    }

    [Fact]
    public void ChangeStatus_ToResolvedWithoutDate_Throws()
    {
        var problem = Problem.Create(Guid.NewGuid(), "Flu", ProblemChronicity.Acute, ProblemCertainty.Confirmed);

        Assert.Throws<ArgumentException>(() => problem.ChangeStatus(ProblemStatus.Resolved));
    }

    [Fact]
    public void ChangeStatus_ToResolvedWithDate_SetsResolvedDate()
    {
        var problem = Problem.Create(Guid.NewGuid(), "Flu", ProblemChronicity.Acute, ProblemCertainty.Confirmed);
        var resolvedDate = DateOnly.FromDateTime(DateTime.UtcNow);

        problem.ChangeStatus(ProblemStatus.Resolved, resolvedDate);

        Assert.Equal(ProblemStatus.Resolved, problem.Status);
        Assert.Equal(resolvedDate, problem.ResolvedDate);
    }

    [Fact]
    public void Create_WithEmptyDescription_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Problem.Create(Guid.NewGuid(), "", ProblemChronicity.Acute, ProblemCertainty.Confirmed));
    }
}
