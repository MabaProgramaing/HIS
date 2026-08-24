using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class PathologyReportTests
{
    private static PathologyReport CreateReport() => PathologyReport.Create(Guid.NewGuid(), "Skin biopsy, left forearm");

    [Fact]
    public void Create_SetsStatusPreliminary_AndRaisesDomainEvent()
    {
        var report = CreateReport();

        Assert.Equal(PathologyReportStatus.Preliminary, report.Status);
        Assert.Single(report.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptySpecimenDescription_Throws()
    {
        Assert.Throws<ArgumentException>(() => PathologyReport.Create(Guid.NewGuid(), ""));
    }

    [Fact]
    public void Finalize_SetsStatusFinal()
    {
        var report = CreateReport();
        var pathologistId = Guid.NewGuid();

        report.Finalize(pathologistId, "Benign nevus", "No malignancy identified", DateTimeOffset.UtcNow);

        Assert.Equal(PathologyReportStatus.Final, report.Status);
        Assert.Equal(pathologistId, report.PathologistId);
        Assert.Equal("Benign nevus", report.Diagnosis);
    }

    [Fact]
    public void Finalize_WithEmptyDiagnosis_Throws()
    {
        var report = CreateReport();

        Assert.Throws<ArgumentException>(() => report.Finalize(Guid.NewGuid(), "", null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Finalize_Twice_Throws()
    {
        var report = CreateReport();
        report.Finalize(Guid.NewGuid(), "Benign nevus", null, DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => report.Finalize(Guid.NewGuid(), "Benign nevus", null, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Amend_BeforeFinalized_Throws()
    {
        var report = CreateReport();

        Assert.Throws<InvalidOperationException>(() => report.Amend());
    }

    [Fact]
    public void Amend_AfterFinal_SetsStatusAmended()
    {
        var report = CreateReport();
        report.Finalize(Guid.NewGuid(), "Benign nevus", null, DateTimeOffset.UtcNow);

        report.Amend();

        Assert.Equal(PathologyReportStatus.Amended, report.Status);
    }

    [Fact]
    public void PathologyReportAmendment_Create_WithEmptyReason_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            PathologyReportAmendment.Create(Guid.NewGuid(), "Corrected margin status", "", Guid.NewGuid(), DateTimeOffset.UtcNow));
    }
}
