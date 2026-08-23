using GreenLand.Domain.Entities.Emr;

namespace GreenLand.Domain.Tests.Entities.Emr;

public class LaboratoryResultTests
{
    private static LaboratoryResult CreateResult(bool criticalFlag = false) =>
        LaboratoryResult.Create(Guid.NewGuid(), Guid.NewGuid(), LaboratoryDomain.Chemistry, "Glucose", criticalFlag: criticalFlag);

    [Fact]
    public void Create_SetsStatusPreliminary_AndRaisesDomainEvent()
    {
        var result = CreateResult();

        Assert.Equal(LaboratoryResultStatus.Preliminary, result.Status);
        Assert.Single(result.DomainEvents);
    }

    [Fact]
    public void Create_WithEmptyTestName_Throws()
    {
        Assert.Throws<ArgumentException>(() => LaboratoryResult.Create(Guid.NewGuid(), Guid.NewGuid(), LaboratoryDomain.Chemistry, ""));
    }

    [Fact]
    public void Verify_FromPreliminary_SetsStatusFinal()
    {
        var result = CreateResult();

        result.Verify(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(LaboratoryResultStatus.Final, result.Status);
        Assert.NotNull(result.VerifiedBy);
    }

    [Fact]
    public void Verify_Twice_Throws()
    {
        var result = CreateResult();
        result.Verify(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => result.Verify(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void CreateCorrection_BeforeFinal_Throws()
    {
        var result = CreateResult();

        Assert.Throws<InvalidOperationException>(() =>
            result.CreateCorrection(100m, null, false, false, null, null, Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void CreateCorrection_AfterFinal_ProducesLinkedNewResult_OriginalUnchanged()
    {
        var result = CreateResult();
        result.Verify(Guid.NewGuid(), DateTimeOffset.UtcNow);

        var correction = result.CreateCorrection(105m, null, true, false, "Repeat elevated", null, Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Equal(LaboratoryResultStatus.Corrected, correction.Status);
        Assert.Equal(result.Id, correction.CorrectsResultId);
        Assert.Equal(105m, correction.NumericResult);
        Assert.True(correction.AbnormalFlag);
        Assert.Single(correction.DomainEvents);

        // The original is never mutated -- still Final, still pointing at nothing.
        Assert.Equal(LaboratoryResultStatus.Final, result.Status);
        Assert.Null(result.CorrectsResultId);
    }

    [Fact]
    public void AcknowledgeCritical_WhenNotCritical_Throws()
    {
        var result = CreateResult(criticalFlag: false);

        Assert.Throws<InvalidOperationException>(() => result.AcknowledgeCritical(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void AcknowledgeCritical_WhenCritical_SetsAcknowledgement()
    {
        var result = CreateResult(criticalFlag: true);
        var acknowledgedBy = Guid.NewGuid();

        result.AcknowledgeCritical(acknowledgedBy, DateTimeOffset.UtcNow);

        Assert.Equal(acknowledgedBy, result.CriticalAcknowledgedBy);
        Assert.NotNull(result.CriticalAcknowledgedAt);
        Assert.Single(result.DomainEvents, e => e is GreenLand.Domain.Events.CriticalLabResultAcknowledgedDomainEvent);
    }

    [Fact]
    public void AcknowledgeCritical_Twice_Throws()
    {
        var result = CreateResult(criticalFlag: true);
        result.AcknowledgeCritical(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() => result.AcknowledgeCritical(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }
}
