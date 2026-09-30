using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// An employee grievance (spec §81): Filed → UnderReview → Resolved/Escalated/Dismissed, with an optional
/// post-outcome appeal. <see cref="EmployeeId"/> is nullable to support anonymous reporting when policy
/// allows it (<see cref="IsAnonymous"/>); <see cref="ConfidentialityLevel"/> reuses the same enum
/// <see cref="EmployeeDocument"/> already carries rather than inventing a parallel confidentiality scale.
/// Investigation activity is tracked via append-only child <see cref="GrievanceInvestigationNote"/> rows.
/// </summary>
public sealed class Grievance : AuditableEntity
{
    public Guid? EmployeeId { get; private set; }

    public bool IsAnonymous { get; private set; }

    public Guid? AgainstEmployeeId { get; private set; }

    public GrievanceCategory Category { get; private set; }

    public string Description { get; private set; } = null!;

    public DateOnly FiledDate { get; private set; }

    public ConfidentialityLevel ConfidentialityLevel { get; private set; }

    public Guid? InvestigatorId { get; private set; }

    public DateOnly? SlaDueDate { get; private set; }

    public GrievanceStatus Status { get; private set; }

    public string? EscalationReason { get; private set; }

    public DateTimeOffset? EscalatedAt { get; private set; }

    public string? ResolutionOutcome { get; private set; }

    public string? ResolutionNotes { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public string? DismissalReason { get; private set; }

    public DateTimeOffset? DismissedAt { get; private set; }

    public bool IsAppealed { get; private set; }

    public string? AppealReason { get; private set; }

    public DateTimeOffset? AppealFiledAt { get; private set; }

    public string? AppealOutcome { get; private set; }

    public DateTimeOffset? AppealResolvedAt { get; private set; }

    private Grievance()
    {
    }

    public static Grievance Create(
        Guid? employeeId, bool isAnonymous, Guid? againstEmployeeId, GrievanceCategory category,
        string description, DateOnly filedDate, ConfidentialityLevel confidentialityLevel)
    {
        if (isAnonymous && employeeId is not null)
            throw new ArgumentException("An anonymous grievance cannot carry a filing employee.", nameof(employeeId));

        if (!isAnonymous && (employeeId is null || employeeId == Guid.Empty))
            throw new ArgumentException("A non-anonymous grievance requires the filing employee.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(description))
            throw new ArgumentException("Description is required.", nameof(description));

        return new Grievance
        {
            EmployeeId = employeeId,
            IsAnonymous = isAnonymous,
            AgainstEmployeeId = againstEmployeeId == Guid.Empty ? null : againstEmployeeId,
            Category = category,
            Description = description.Trim(),
            FiledDate = filedDate,
            ConfidentialityLevel = confidentialityLevel,
            Status = GrievanceStatus.Filed
        };
    }

    /// <summary>
    /// Puts the grievance under review with a named investigator (spec §81).
    ///
    /// <para>
    /// <b>An interested party cannot investigate (HIS-234).</b> Neither the person the grievance is filed
    /// <i>against</i> nor the person who filed it may be the investigator. This is the rule this codebase
    /// already states three times, each time thrown from the entity: <c>PharmacyBreakGlassAccess.Review</c>
    /// (<i>"Break-glass access is not reviewed by the person who opened it"</i>),
    /// <c>OnCallAssignment</c> (<i>"An employee cannot be their own backup"</i>) and
    /// <c>WorkflowDelegation</c> (<i>"A user cannot delegate to themselves"</i>). It lives here rather than
    /// only in the handler because the entity is the layer that cannot be bypassed.
    /// </para>
    ///
    /// <para>
    /// <b>Both ids are nullable and the comparison has to survive that.</b> A grievance filed against no
    /// named person leaves <see cref="AgainstEmployeeId"/> null, and an anonymous one leaves
    /// <see cref="EmployeeId"/> null by construction -- <see cref="Create"/> refuses an anonymous grievance
    /// that carries a filing employee. Comparing a Guid to a null Guid? is false, so neither case is
    /// blocked, which is what keeps this guard from refusing assignments it has no business refusing.
    /// </para>
    /// </summary>
    public void AssignInvestigator(Guid investigatorId, DateOnly? slaDueDate)
    {
        if (Status != GrievanceStatus.Filed)
            throw new InvalidOperationException("Only a filed grievance can be assigned an investigator.");

        if (investigatorId == Guid.Empty)
            throw new ArgumentException("Investigator is required.", nameof(investigatorId));

        if (investigatorId == AgainstEmployeeId)
            throw new ArgumentException("A grievance is not investigated by the person it is filed against.", nameof(investigatorId));

        if (investigatorId == EmployeeId)
            throw new ArgumentException("A grievance is not investigated by the person who filed it.", nameof(investigatorId));

        InvestigatorId = investigatorId;
        SlaDueDate = slaDueDate;
        Status = GrievanceStatus.UnderReview;
    }

    public void Escalate(string reason, DateTimeOffset escalatedAt)
    {
        if (Status != GrievanceStatus.UnderReview)
            throw new InvalidOperationException("Only a grievance under review can be escalated.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Escalation reason is required.", nameof(reason));

        EscalationReason = reason.Trim();
        EscalatedAt = escalatedAt;
        Status = GrievanceStatus.Escalated;
    }

    public void Resolve(string outcome, string? notes, DateTimeOffset resolvedAt)
    {
        if (Status is not (GrievanceStatus.UnderReview or GrievanceStatus.Escalated))
            throw new InvalidOperationException("Only a grievance under review or escalated can be resolved.");

        if (string.IsNullOrWhiteSpace(outcome))
            throw new ArgumentException("Resolution outcome is required.", nameof(outcome));

        ResolutionOutcome = outcome.Trim();
        ResolutionNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        ResolvedAt = resolvedAt;
        Status = GrievanceStatus.Resolved;
    }

    public void Dismiss(string reason, DateTimeOffset dismissedAt)
    {
        if (Status is not (GrievanceStatus.UnderReview or GrievanceStatus.Escalated))
            throw new InvalidOperationException("Only a grievance under review or escalated can be dismissed.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Dismissal reason is required.", nameof(reason));

        DismissalReason = reason.Trim();
        DismissedAt = dismissedAt;
        Status = GrievanceStatus.Dismissed;
    }

    public void FileAppeal(string reason, DateTimeOffset filedAt)
    {
        if (Status is not (GrievanceStatus.Resolved or GrievanceStatus.Dismissed))
            throw new InvalidOperationException("Only a resolved or dismissed grievance can be appealed.");

        if (IsAppealed)
            throw new InvalidOperationException("This grievance has already been appealed.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Appeal reason is required.", nameof(reason));

        IsAppealed = true;
        AppealReason = reason.Trim();
        AppealFiledAt = filedAt;
    }

    public void ResolveAppeal(string outcome, DateTimeOffset resolvedAt)
    {
        if (!IsAppealed)
            throw new InvalidOperationException("No appeal has been filed for this grievance.");

        if (AppealResolvedAt is not null)
            throw new InvalidOperationException("This grievance's appeal has already been resolved.");

        if (string.IsNullOrWhiteSpace(outcome))
            throw new ArgumentException("Appeal outcome is required.", nameof(outcome));

        AppealOutcome = outcome.Trim();
        AppealResolvedAt = resolvedAt;
    }
}
