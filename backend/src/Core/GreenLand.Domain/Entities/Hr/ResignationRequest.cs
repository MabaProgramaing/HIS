using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §15.3/§15.1's "Resignation" request type (P1 gap-analysis finding: genuinely absent --
/// only HR-initiated <see cref="OffboardingCase"/> existed, with no employee-submitted "I resign" concept
/// at all). A genuine ESS request, not itself the full offboarding process: submitting one starts a
/// conversation, not an irreversible action -- <see cref="Acknowledge"/>/<see cref="Reject"/> let a
/// manager or HR respond first, and only once acknowledged does <see cref="MarkProcessed"/> (called by
/// the same real <see cref="OffboardingCase.Create"/> path HR already uses) actually open the employee's
/// real offboarding case, carrying <see cref="TerminationReason.Resignation"/> forward as its reason.
/// Deliberately not wired to the shared Workflow platform, matching this codebase's existing
/// <see cref="ShiftSwapRequest"/>/<see cref="OvertimeRequest"/> precedent of a plain single-step
/// Acknowledge/Reject rather than every ESS request needing the full shared-platform integration.</summary>
public sealed class ResignationRequest : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public DateOnly RequestedLastWorkingDate { get; private set; }

    public string? Reason { get; private set; }

    public ResignationRequestStatus Status { get; private set; }

    public string? DecisionComments { get; private set; }

    /// <summary>Set only once <see cref="MarkProcessed"/> runs -- the real <see cref="OffboardingCase"/>
    /// this request became.</summary>
    public Guid? OffboardingCaseId { get; private set; }

    private ResignationRequest()
    {
    }

    public static ResignationRequest Submit(Guid employeeId, DateOnly requestedLastWorkingDate, string? reason)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        return new ResignationRequest
        {
            EmployeeId = employeeId,
            RequestedLastWorkingDate = requestedLastWorkingDate,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            Status = ResignationRequestStatus.Submitted
        };
    }

    public void Acknowledge(string? comments)
    {
        if (Status != ResignationRequestStatus.Submitted)
            throw new InvalidOperationException("Only a submitted resignation request can be acknowledged.");

        Status = ResignationRequestStatus.Acknowledged;
        DecisionComments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
    }

    public void Reject(string? comments)
    {
        if (Status != ResignationRequestStatus.Submitted)
            throw new InvalidOperationException("Only a submitted resignation request can be rejected.");

        Status = ResignationRequestStatus.Rejected;
        DecisionComments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
    }

    /// <summary>Records which real <see cref="OffboardingCase"/> this acknowledged request became -- the
    /// handler creates that case itself via the same <c>CreateOffboardingCaseCommandHandler</c> HR already
    /// uses; this method only marks the request as having been carried through.</summary>
    public void MarkProcessed(Guid offboardingCaseId)
    {
        if (Status != ResignationRequestStatus.Acknowledged)
            throw new InvalidOperationException("Only an acknowledged resignation request can be processed into an offboarding case.");

        Status = ResignationRequestStatus.Processed;
        OffboardingCaseId = offboardingCaseId;
    }
}
