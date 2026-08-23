using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class ImagingStudyTests
{
    private static ImagingStudy CreateStudy() =>
        ImagingStudy.Create(Guid.NewGuid(), ImagingModality.XRay, "Chest", Laterality.NotApplicable, Guid.NewGuid(), "Cough");

    [Fact]
    public void Create_SetsStatusOrdered_AndRaisesDomainEvent()
    {
        var study = CreateStudy();

        Assert.Equal(ImagingStudyStatus.Ordered, study.Status);
        Assert.Single(study.DomainEvents);
    }

    [Fact]
    public void Create_External_SetsStatusCompleted_AndRequiresSourceFacility()
    {
        Assert.Throws<ArgumentException>(() =>
            ImagingStudy.Create(Guid.NewGuid(), ImagingModality.CT, "Head", Laterality.NotApplicable, Guid.NewGuid(), "Trauma", isExternal: true));

        var study = ImagingStudy.Create(
            Guid.NewGuid(), ImagingModality.CT, "Head", Laterality.NotApplicable, Guid.NewGuid(), "Trauma",
            isExternal: true, sourceFacility: "City Hospital");

        Assert.Equal(ImagingStudyStatus.Completed, study.Status);
        Assert.Equal("City Hospital", study.SourceFacility);
    }

    [Fact]
    public void RecordReport_SetsStatusReported()
    {
        var study = CreateStudy();
        var radiologistId = Guid.NewGuid();

        study.RecordReport(radiologistId, "No acute findings.", "Normal", null, DateTimeOffset.UtcNow);

        Assert.Equal(ImagingStudyStatus.Reported, study.Status);
        Assert.Equal(radiologistId, study.RadiologistId);
        Assert.Equal("No acute findings.", study.Report);
        Assert.Equal(2, study.DomainEvents.Count);
    }

    [Fact]
    public void RecordReport_WithEmptyReport_Throws()
    {
        var study = CreateStudy();

        Assert.Throws<ArgumentException>(() => study.RecordReport(Guid.NewGuid(), "", null, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void RecordReport_OnCancelledStudy_Throws()
    {
        var study = CreateStudy();
        study.ChangeStatus(ImagingStudyStatus.Cancelled);

        Assert.Throws<InvalidOperationException>(() => study.RecordReport(Guid.NewGuid(), "Report", null, null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void ChangeStatus_OnCancelledStudy_Throws()
    {
        var study = CreateStudy();
        study.ChangeStatus(ImagingStudyStatus.Cancelled);

        Assert.Throws<InvalidOperationException>(() => study.ChangeStatus(ImagingStudyStatus.Scheduled));
    }
}
