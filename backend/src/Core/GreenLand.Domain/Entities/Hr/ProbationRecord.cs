using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One employee's structured probation period (spec §20): joining -&gt; a sequence of checkpoint reviews
/// (<see cref="ProbationReview"/>) -&gt; a final outcome. <see cref="CurrentEndDate"/> starts at
/// StartDate + PeriodMonths and only moves when an <see cref="ProbationOutcome.ExtendProbation"/>
/// outcome is applied.
/// </summary>
public sealed class ProbationRecord : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid? ContractId { get; private set; }

    public DateOnly StartDate { get; private set; }

    public int PeriodMonths { get; private set; }

    public DateOnly CurrentEndDate { get; private set; }

    public int ExtensionCount { get; private set; }

    public ProbationStatus Status { get; private set; }

    private ProbationRecord()
    {
    }

    public static ProbationRecord Create(Guid employeeId, Guid? contractId, DateOnly startDate, int periodMonths)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (periodMonths <= 0)
            throw new ArgumentException("Probation period must be greater than zero months.", nameof(periodMonths));

        return new ProbationRecord
        {
            EmployeeId = employeeId,
            ContractId = contractId,
            StartDate = startDate,
            PeriodMonths = periodMonths,
            CurrentEndDate = startDate.AddMonths(periodMonths),
            ExtensionCount = 0,
            Status = ProbationStatus.InProgress
        };
    }

    public bool IsOpen => Status is ProbationStatus.InProgress or ProbationStatus.Extended or ProbationStatus.ImprovementPlan;

    public void ApplyOutcome(ProbationOutcome outcome, DateOnly? newEndDate)
    {
        if (!IsOpen)
            throw new InvalidOperationException("This probation record has already reached a final decision.");

        switch (outcome)
        {
            case ProbationOutcome.ConfirmEmployment:
                Status = ProbationStatus.Confirmed;
                break;

            case ProbationOutcome.ExtendProbation:
                if (newEndDate is null || newEndDate <= CurrentEndDate)
                    throw new ArgumentException("The new end date must be after the current probation end date.", nameof(newEndDate));

                CurrentEndDate = newEndDate.Value;
                ExtensionCount++;
                Status = ProbationStatus.Extended;
                break;

            case ProbationOutcome.ImprovementPlan:
                Status = ProbationStatus.ImprovementPlan;
                break;

            case ProbationOutcome.TerminateEmployment:
                Status = ProbationStatus.Terminated;
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(outcome));
        }
    }
}
