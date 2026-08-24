using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class AnatomicalFindingTests
{
    private static AnatomicalFinding CreateFinding() => AnatomicalFinding.Create(
        Guid.NewGuid(), Guid.NewGuid(), Laterality.Right, FindingCategory.Injury, "ACL tear suspicion",
        "Severe pain on the right knee after a fall", FindingSeverity.Severe, FindingVerificationStatus.Unconfirmed);

    [Fact]
    public void Create_SetsClinicalStatusActive()
    {
        var finding = CreateFinding();

        Assert.Equal(FindingClinicalStatus.Active, finding.ClinicalStatus);
        Assert.Single(finding.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyDescription_Throws()
    {
        Assert.Throws<ArgumentException>(() => AnatomicalFinding.Create(
            Guid.NewGuid(), Guid.NewGuid(), Laterality.Right, FindingCategory.Injury, "ACL tear suspicion",
            "", FindingSeverity.Severe, FindingVerificationStatus.Unconfirmed));
    }

    [Fact]
    public void ChangeStatus_ToResolvedWithoutDate_Throws()
    {
        var finding = CreateFinding();

        Assert.Throws<ArgumentException>(() => finding.ChangeStatus(FindingClinicalStatus.Resolved));
    }

    [Fact]
    public void ChangeStatus_ToResolvedWithDate_SetsResolutionDate()
    {
        var finding = CreateFinding();
        var resolutionDate = DateOnly.FromDateTime(DateTime.UtcNow);

        finding.ChangeStatus(FindingClinicalStatus.Resolved, resolutionDate);

        Assert.Equal(FindingClinicalStatus.Resolved, finding.ClinicalStatus);
        Assert.Equal(resolutionDate, finding.ResolutionDate);
    }

    [Fact]
    public void LinkDiagnoses_WithConfirmedDiagnosis_SetsVerificationStatusConfirmed()
    {
        var finding = CreateFinding();
        var confirmedDiagnosisId = Guid.NewGuid();

        finding.LinkDiagnoses(null, confirmedDiagnosisId);

        Assert.Equal(confirmedDiagnosisId, finding.ConfirmedDiagnosisId);
        Assert.Equal(FindingVerificationStatus.Confirmed, finding.VerificationStatus);
    }

    [Fact]
    public void LinkDiagnoses_WithOnlySuspectedDiagnosis_DoesNotChangeVerificationStatus()
    {
        var finding = CreateFinding();
        var suspectedDiagnosisId = Guid.NewGuid();

        finding.LinkDiagnoses(suspectedDiagnosisId, null);

        Assert.Equal(suspectedDiagnosisId, finding.SuspectedDiagnosisId);
        Assert.Equal(FindingVerificationStatus.Unconfirmed, finding.VerificationStatus);
    }
}
