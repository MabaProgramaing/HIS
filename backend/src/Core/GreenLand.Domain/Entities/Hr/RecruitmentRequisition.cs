using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A request to fill a specific vacant <see cref="Position"/> (spec §11). Runs through a sequential
/// approval chain (<see cref="RequisitionApprovalStage"/>: Department Manager → HR → Finance → Executive)
/// before it can be published for candidates to apply against -- routed through the shared workflow
/// platform's "hr-requisition-approval" definition (the hiring manager's own manager, then HR Officer,
/// Finance Approver, and Executive Approver roles in turn) when it can resolve every stage's assignee,
/// degrading to HR's own Approve/Reject screens otherwise -- see
/// <c>Features/Workflow/Integration/HrRequisition/StartRequisitionApprovalWorkflowHandler</c>.
/// </summary>
public sealed class RecruitmentRequisition : AuditableEntity
{
    public string RequisitionNumber { get; private set; } = null!;

    public Guid PositionId { get; private set; }

    public RequisitionType RequisitionType { get; private set; }

    public Guid? ReplacementEmployeeId { get; private set; }

    public int VacancyCount { get; private set; }

    public int FilledCount { get; private set; }

    public string Justification { get; private set; } = null!;

    public decimal? Budget { get; private set; }

    public decimal? ExpectedSalaryMin { get; private set; }

    public decimal? ExpectedSalaryMax { get; private set; }

    public Guid HiringManagerId { get; private set; }

    public Guid? RecruiterId { get; private set; }

    public RequisitionPriority Priority { get; private set; }

    public DateOnly? RequiredHireDate { get; private set; }

    public RecruitmentChannel RecruitmentChannel { get; private set; }

    public RequisitionStatus Status { get; private set; }

    public RequisitionApprovalStage? CurrentApprovalStage { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    private RecruitmentRequisition()
    {
    }

    public static RecruitmentRequisition Create(
        string requisitionNumber,
        Guid positionId,
        RequisitionType requisitionType,
        Guid? replacementEmployeeId,
        int vacancyCount,
        string justification,
        decimal? budget,
        decimal? expectedSalaryMin,
        decimal? expectedSalaryMax,
        Guid hiringManagerId,
        Guid? recruiterId,
        RequisitionPriority priority,
        DateOnly? requiredHireDate,
        RecruitmentChannel recruitmentChannel)
    {
        if (string.IsNullOrWhiteSpace(requisitionNumber))
            throw new ArgumentException("Requisition number is required.", nameof(requisitionNumber));

        if (positionId == Guid.Empty)
            throw new ArgumentException("Position is required.", nameof(positionId));

        if (requisitionType == RequisitionType.Replacement && replacementEmployeeId is null)
            throw new ArgumentException("A replacement requisition must reference the departing employee.", nameof(replacementEmployeeId));

        if (vacancyCount <= 0)
            throw new ArgumentException("Vacancy count must be at least 1.", nameof(vacancyCount));

        if (string.IsNullOrWhiteSpace(justification))
            throw new ArgumentException("Justification is required.", nameof(justification));

        if (hiringManagerId == Guid.Empty)
            throw new ArgumentException("Hiring manager is required.", nameof(hiringManagerId));

        if (expectedSalaryMax is not null && expectedSalaryMin is not null && expectedSalaryMax < expectedSalaryMin)
            throw new ArgumentException("Maximum expected salary cannot be less than the minimum.", nameof(expectedSalaryMax));

        return new RecruitmentRequisition
        {
            RequisitionNumber = requisitionNumber.Trim().ToUpperInvariant(),
            PositionId = positionId,
            RequisitionType = requisitionType,
            ReplacementEmployeeId = requisitionType == RequisitionType.Replacement ? replacementEmployeeId : null,
            VacancyCount = vacancyCount,
            FilledCount = 0,
            Justification = justification.Trim(),
            Budget = budget,
            ExpectedSalaryMin = expectedSalaryMin,
            ExpectedSalaryMax = expectedSalaryMax,
            HiringManagerId = hiringManagerId,
            RecruiterId = recruiterId,
            Priority = priority,
            RequiredHireDate = requiredHireDate,
            RecruitmentChannel = recruitmentChannel,
            Status = RequisitionStatus.Draft
        };
    }

    public void UpdateDraftTerms(
        RequisitionType requisitionType,
        Guid? replacementEmployeeId,
        int vacancyCount,
        string justification,
        decimal? budget,
        decimal? expectedSalaryMin,
        decimal? expectedSalaryMax,
        Guid hiringManagerId,
        Guid? recruiterId,
        RequisitionPriority priority,
        DateOnly? requiredHireDate,
        RecruitmentChannel recruitmentChannel)
    {
        if (Status != RequisitionStatus.Draft)
            throw new InvalidOperationException("Only a draft requisition's terms can be edited directly.");

        if (requisitionType == RequisitionType.Replacement && replacementEmployeeId is null)
            throw new ArgumentException("A replacement requisition must reference the departing employee.", nameof(replacementEmployeeId));

        if (vacancyCount <= 0)
            throw new ArgumentException("Vacancy count must be at least 1.", nameof(vacancyCount));

        if (string.IsNullOrWhiteSpace(justification))
            throw new ArgumentException("Justification is required.", nameof(justification));

        if (hiringManagerId == Guid.Empty)
            throw new ArgumentException("Hiring manager is required.", nameof(hiringManagerId));

        if (expectedSalaryMax is not null && expectedSalaryMin is not null && expectedSalaryMax < expectedSalaryMin)
            throw new ArgumentException("Maximum expected salary cannot be less than the minimum.", nameof(expectedSalaryMax));

        RequisitionType = requisitionType;
        ReplacementEmployeeId = requisitionType == RequisitionType.Replacement ? replacementEmployeeId : null;
        VacancyCount = vacancyCount;
        Justification = justification.Trim();
        Budget = budget;
        ExpectedSalaryMin = expectedSalaryMin;
        ExpectedSalaryMax = expectedSalaryMax;
        HiringManagerId = hiringManagerId;
        RecruiterId = recruiterId;
        Priority = priority;
        RequiredHireDate = requiredHireDate;
        RecruitmentChannel = recruitmentChannel;
    }

    public void SubmitForApproval()
    {
        if (Status != RequisitionStatus.Draft)
            throw new InvalidOperationException("Only a draft requisition can be submitted for approval.");

        AddDomainEvent(new Events.RequisitionSubmittedForApprovalDomainEvent(Id, HiringManagerId));

        Status = RequisitionStatus.PendingApproval;
        CurrentApprovalStage = RequisitionApprovalStage.DepartmentManager;
    }

    /// <summary>Advances the requisition to the next approval stage, or to <see cref="RequisitionStatus.Approved"/> once the executive stage clears.</summary>
    public void AdvanceApproval()
    {
        if (Status != RequisitionStatus.PendingApproval || CurrentApprovalStage is null)
            throw new InvalidOperationException("The requisition is not awaiting approval.");

        if (CurrentApprovalStage == RequisitionApprovalStage.Executive)
        {
            Status = RequisitionStatus.Approved;
            CurrentApprovalStage = null;
        }
        else
        {
            CurrentApprovalStage += 1;
        }
    }

    public void Reject()
    {
        if (Status != RequisitionStatus.PendingApproval)
            throw new InvalidOperationException("Only a requisition pending approval can be rejected.");

        Status = RequisitionStatus.Rejected;
        CurrentApprovalStage = null;
    }

    public void Publish(DateTimeOffset publishedAt)
    {
        if (Status != RequisitionStatus.Approved)
            throw new InvalidOperationException("Only an approved requisition can be published.");

        Status = RequisitionStatus.Published;
        PublishedAt = publishedAt;
    }

    public void PutOnHold()
    {
        if (Status != RequisitionStatus.Published)
            throw new InvalidOperationException("Only a published requisition can be put on hold.");

        Status = RequisitionStatus.OnHold;
    }

    public void Resume()
    {
        if (Status != RequisitionStatus.OnHold)
            throw new InvalidOperationException("Only a requisition on hold can be resumed.");

        Status = RequisitionStatus.Published;
    }

    public void Cancel()
    {
        if (Status is RequisitionStatus.Closed or RequisitionStatus.Cancelled)
            throw new InvalidOperationException("This requisition is already closed.");

        Status = RequisitionStatus.Cancelled;
    }

    /// <summary>Records that one vacancy under this requisition was filled; auto-closes once the target count is reached.</summary>
    public void RecordFill(DateTimeOffset filledAt)
    {
        if (Status is not (RequisitionStatus.Published or RequisitionStatus.OnHold))
            throw new InvalidOperationException("Only a published requisition can record a fill.");

        FilledCount += 1;

        if (FilledCount >= VacancyCount)
        {
            Status = RequisitionStatus.Closed;
            ClosedAt = filledAt;
        }
    }
}
