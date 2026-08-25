using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class GrievanceTests
{
    private static readonly DateOnly FiledDate = new(2026, 1, 15);

    [Fact]
    public void Create_Anonymous_WithEmployeeId_Throws()
    {
        Assert.Throws<ArgumentException>(() => Grievance.Create(
            Guid.NewGuid(), true, null, GrievanceCategory.Harassment, "Details", FiledDate, ConfidentialityLevel.Restricted));
    }

    [Fact]
    public void Create_NotAnonymous_WithoutEmployeeId_Throws()
    {
        Assert.Throws<ArgumentException>(() => Grievance.Create(
            null, false, null, GrievanceCategory.Harassment, "Details", FiledDate, ConfidentialityLevel.Restricted));
    }

    [Fact]
    public void Create_Anonymous_Valid_StartsFiled()
    {
        var grievance = Grievance.Create(
            null, true, null, GrievanceCategory.WorkplaceConflict, "Details", FiledDate, ConfidentialityLevel.Confidential);

        Assert.Equal(GrievanceStatus.Filed, grievance.Status);
        Assert.True(grievance.IsAnonymous);
    }

    [Fact]
    public void AssignInvestigator_FromFiled_MovesToUnderReview()
    {
        var grievance = CreateValidGrievance();

        grievance.AssignInvestigator(Guid.NewGuid(), FiledDate.AddDays(14));

        Assert.Equal(GrievanceStatus.UnderReview, grievance.Status);
    }

    [Fact]
    public void AssignInvestigator_WhenNotFiled_Throws()
    {
        var grievance = CreateValidGrievance();
        grievance.AssignInvestigator(Guid.NewGuid(), null);

        Assert.Throws<InvalidOperationException>(() => grievance.AssignInvestigator(Guid.NewGuid(), null));
    }

    [Fact]
    public void Escalate_BeforeUnderReview_Throws()
    {
        var grievance = CreateValidGrievance();

        Assert.Throws<InvalidOperationException>(() => grievance.Escalate("Needs senior HR", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Escalate_FromUnderReview_MovesToEscalated()
    {
        var grievance = CreateValidGrievance();
        grievance.AssignInvestigator(Guid.NewGuid(), null);

        grievance.Escalate("Needs senior HR", DateTimeOffset.UtcNow);

        Assert.Equal(GrievanceStatus.Escalated, grievance.Status);
    }

    [Fact]
    public void Resolve_FromEscalated_MovesToResolved()
    {
        var grievance = CreateValidGrievance();
        grievance.AssignInvestigator(Guid.NewGuid(), null);
        grievance.Escalate("Needs senior HR", DateTimeOffset.UtcNow);

        grievance.Resolve("Mediated agreement reached", "Both parties satisfied", DateTimeOffset.UtcNow);

        Assert.Equal(GrievanceStatus.Resolved, grievance.Status);
    }

    [Fact]
    public void Dismiss_FromUnderReview_MovesToDismissed()
    {
        var grievance = CreateValidGrievance();
        grievance.AssignInvestigator(Guid.NewGuid(), null);

        grievance.Dismiss("No policy violation found", DateTimeOffset.UtcNow);

        Assert.Equal(GrievanceStatus.Dismissed, grievance.Status);
    }

    [Fact]
    public void FileAppeal_BeforeResolution_Throws()
    {
        var grievance = CreateValidGrievance();
        grievance.AssignInvestigator(Guid.NewGuid(), null);

        Assert.Throws<InvalidOperationException>(() => grievance.FileAppeal("Disagree with outcome", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void FileAppeal_AfterResolution_SetsIsAppealed()
    {
        var grievance = CreateValidGrievance();
        grievance.AssignInvestigator(Guid.NewGuid(), null);
        grievance.Resolve("Outcome", null, DateTimeOffset.UtcNow);

        grievance.FileAppeal("Disagree with outcome", DateTimeOffset.UtcNow);

        Assert.True(grievance.IsAppealed);
        Assert.Equal(GrievanceStatus.Resolved, grievance.Status);
    }

    [Fact]
    public void FileAppeal_WhenAlreadyAppealed_Throws()
    {
        var grievance = CreateValidGrievance();
        grievance.AssignInvestigator(Guid.NewGuid(), null);
        grievance.Resolve("Outcome", null, DateTimeOffset.UtcNow);
        grievance.FileAppeal("Disagree", DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => grievance.FileAppeal("Disagree again", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ResolveAppeal_BeforeFiled_Throws()
    {
        var grievance = CreateValidGrievance();
        grievance.AssignInvestigator(Guid.NewGuid(), null);
        grievance.Resolve("Outcome", null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => grievance.ResolveAppeal("Upheld", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ResolveAppeal_AfterFiled_Succeeds()
    {
        var grievance = CreateValidGrievance();
        grievance.AssignInvestigator(Guid.NewGuid(), null);
        grievance.Resolve("Outcome", null, DateTimeOffset.UtcNow);
        grievance.FileAppeal("Disagree", DateTimeOffset.UtcNow);

        grievance.ResolveAppeal("Original outcome upheld", DateTimeOffset.UtcNow);

        Assert.NotNull(grievance.AppealResolvedAt);
    }

    private static Grievance CreateValidGrievance() => Grievance.Create(
        Guid.NewGuid(), false, Guid.NewGuid(), GrievanceCategory.UnfairTreatment, "Details of the grievance",
        FiledDate, ConfidentialityLevel.Confidential);
}
