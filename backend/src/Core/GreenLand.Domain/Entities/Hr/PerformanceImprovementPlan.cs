using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A Performance Improvement Plan (spec §69). <see cref="Outcome"/> doubles as the plan's current status
/// (see <see cref="PipOutcome"/>): <see cref="PipOutcome.InProgress"/>/<see cref="PipOutcome.Extended"/> are
/// open, <see cref="PipOutcome.Successful"/>/<see cref="PipOutcome.Unsuccessful"/> are closed. Child
/// <see cref="PipObjective"/> rows track the concrete goals the plan sets; <see cref="Close"/> refuses to
/// mark a plan <see cref="PipOutcome.Successful"/> while any objective is still open (the caller pre-checks
/// and passes the answer in, since the plan does not hold its objectives in memory) -- an Unsuccessful
/// close is always allowed regardless of open objectives, since "the plan failed" doesn't require every
/// objective to have been individually closed out first.
/// </summary>
public sealed class PerformanceImprovementPlan : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid ManagerId { get; private set; }

    public Guid? HrRepresentativeId { get; private set; }

    public string Issue { get; private set; } = null!;

    public string ExpectedImprovement { get; private set; } = null!;

    public string? SupportProvided { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly EndDate { get; private set; }

    public PipOutcome Outcome { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public string? ClosureNotes { get; private set; }

    private PerformanceImprovementPlan()
    {
    }

    public static PerformanceImprovementPlan Create(
        Guid employeeId, Guid managerId, string issue, string expectedImprovement, string? supportProvided,
        DateOnly startDate, DateOnly endDate, Guid? hrRepresentativeId = null)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (managerId == Guid.Empty)
            throw new ArgumentException("Manager is required.", nameof(managerId));

        if (string.IsNullOrWhiteSpace(issue))
            throw new ArgumentException("Issue is required.", nameof(issue));

        if (string.IsNullOrWhiteSpace(expectedImprovement))
            throw new ArgumentException("Expected improvement is required.", nameof(expectedImprovement));

        if (endDate <= startDate)
            throw new ArgumentException("End date must be after the start date.", nameof(endDate));

        return new PerformanceImprovementPlan
        {
            EmployeeId = employeeId,
            ManagerId = managerId,
            HrRepresentativeId = hrRepresentativeId,
            Issue = issue.Trim(),
            ExpectedImprovement = expectedImprovement.Trim(),
            SupportProvided = string.IsNullOrWhiteSpace(supportProvided) ? null : supportProvided.Trim(),
            StartDate = startDate,
            EndDate = endDate,
            Outcome = PipOutcome.InProgress
        };
    }

    public void Extend(DateOnly newEndDate)
    {
        if (Outcome != PipOutcome.InProgress)
            throw new InvalidOperationException("Only an in-progress plan can be extended.");

        if (newEndDate <= EndDate)
            throw new ArgumentException("The new end date must be after the current end date.", nameof(newEndDate));

        EndDate = newEndDate;
        Outcome = PipOutcome.Extended;
    }

    public void Close(PipOutcome outcome, string? closureNotes, bool hasOpenObjectives, DateTimeOffset closedAt)
    {
        if (Outcome is not (PipOutcome.InProgress or PipOutcome.Extended))
            throw new InvalidOperationException("Only an in-progress or extended plan can be closed.");

        if (outcome is not (PipOutcome.Successful or PipOutcome.Unsuccessful))
            throw new ArgumentException("A plan can only be closed as Successful or Unsuccessful.", nameof(outcome));

        if (outcome == PipOutcome.Successful && hasOpenObjectives)
            throw new InvalidOperationException("Cannot close a plan as Successful while objectives are still open.");

        Outcome = outcome;
        ClosureNotes = string.IsNullOrWhiteSpace(closureNotes) ? null : closureNotes.Trim();
        ClosedAt = closedAt;
    }
}
