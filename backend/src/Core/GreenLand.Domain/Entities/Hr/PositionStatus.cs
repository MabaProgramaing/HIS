namespace GreenLand.Domain.Entities.Hr;

/// <summary>Stored as a string, so member order/numeric value is display-only.</summary>
public enum PositionStatus
{
    Vacant = 1,
    Filled = 2,
    Frozen = 3,
    Abolished = 4,

    /// <summary>Budgeted headcount for this seat is only partly covered right now (P1 gap-analysis
    /// finding) -- an explicit HR classification (<see cref="Position.MarkPartiallyFilled"/>), not an
    /// automatic FTE-sum computation over every employee assigned to the position: this codebase's Hire/
    /// Transfer/Promote/Terminate handlers all call the existing binary <see cref="Position.MarkFilled"/>/
    /// <see cref="Position.MarkVacant"/> unconditionally today, and retrofitting real FTE-share tracking
    /// into all of them is a genuinely separate, much larger change than adding this one classification.</summary>
    PartiallyFilled = 5,

    /// <summary>Approved and budgeted for a hire starting on a future effective date -- not open for
    /// hiring yet (P1 gap-analysis finding). Set by <see cref="Position.ScheduleForFuture"/>; cleared by
    /// <see cref="Position.OpenForHiring"/> once the effective date arrives (see the daily
    /// <c>OpenFuturePositionsJob</c>).</summary>
    Future = 6
}
