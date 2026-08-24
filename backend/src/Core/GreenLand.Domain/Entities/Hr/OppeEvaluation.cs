using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Ongoing Professional Practice Evaluation for one evaluation period (spec §27). Data-source metrics (patient outcomes, complications, peer review, etc.) are recorded as a free-text summary rather than a fixed schema, since the spec lists them as potential/example sources, not a mandated column set.</summary>
public sealed class OppeEvaluation : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public DateOnly PeriodStart { get; private set; }

    public DateOnly PeriodEnd { get; private set; }

    public OppeStatus Status { get; private set; }

    public OppeResult? OverallResult { get; private set; }

    public Guid? ReviewerId { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? MetricsSummary { get; private set; }

    public string? Notes { get; private set; }

    private OppeEvaluation()
    {
    }

    public static OppeEvaluation Create(Guid employeeId, DateOnly periodStart, DateOnly periodEnd, string? metricsSummary, string? notes)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (periodEnd < periodStart)
            throw new ArgumentException("Period end cannot be before the period start.", nameof(periodEnd));

        return new OppeEvaluation
        {
            EmployeeId = employeeId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            Status = OppeStatus.InProgress,
            MetricsSummary = string.IsNullOrWhiteSpace(metricsSummary) ? null : metricsSummary.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }

    public void UpdateMetrics(string? metricsSummary, string? notes)
    {
        if (Status != OppeStatus.InProgress)
            throw new InvalidOperationException("Only an in-progress evaluation can be updated.");

        MetricsSummary = string.IsNullOrWhiteSpace(metricsSummary) ? null : metricsSummary.Trim();
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Complete(Guid reviewerId, OppeResult overallResult, DateTimeOffset reviewedAt)
    {
        if (Status != OppeStatus.InProgress)
            throw new InvalidOperationException("Only an in-progress evaluation can be completed.");

        if (reviewerId == Guid.Empty)
            throw new ArgumentException("Reviewer is required.", nameof(reviewerId));

        Status = OppeStatus.Completed;
        OverallResult = overallResult;
        ReviewerId = reviewerId;
        ReviewedAt = reviewedAt;
    }
}
