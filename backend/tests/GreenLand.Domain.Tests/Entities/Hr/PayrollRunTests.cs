using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Tests.Entities.Hr;

public class PayrollRunTests
{
    private static PayrollRun CreateRunPendingApproval(Guid? facilityId = null)
    {
        var run = PayrollRun.Create(
            "PR-0001", facilityId, PayrollRunType.Regular, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), null);
        run.StartDataCollection();
        run.Calculate(false, null);
        run.Validate();
        run.CompleteExceptionReview();
        run.SubmitForApproval();
        run.ClearDomainEvents();

        return run;
    }

    [Fact]
    public void AdvanceApproval_HrStage_DoesNotRaisePayrollFinalizedDomainEvent()
    {
        var run = CreateRunPendingApproval();

        run.AdvanceApproval(DateTimeOffset.UtcNow);

        Assert.Equal(PayrollApprovalStage.FinanceApproval, run.CurrentApprovalStage);
        Assert.Equal(PayrollRunStatus.PendingApproval, run.Status);
        Assert.Empty(run.DomainEvents);
    }

    [Fact]
    public void AdvanceApproval_FinanceStage_RaisesPayrollFinalizedDomainEvent()
    {
        var facilityId = Guid.NewGuid();
        var run = CreateRunPendingApproval(facilityId);
        run.AdvanceApproval(DateTimeOffset.UtcNow);
        run.ClearDomainEvents();

        var finalizedAt = DateTimeOffset.UtcNow;
        run.AdvanceApproval(finalizedAt);

        Assert.Equal(PayrollRunStatus.Finalized, run.Status);
        var domainEvent = Assert.Single(run.DomainEvents);
        var finalized = Assert.IsType<PayrollFinalizedDomainEvent>(domainEvent);
        Assert.Equal(run.Id, finalized.PayrollRunId);
        Assert.Equal(facilityId, finalized.FacilityId);
        Assert.Equal(finalizedAt, finalized.FinalizedAt);
    }
}
