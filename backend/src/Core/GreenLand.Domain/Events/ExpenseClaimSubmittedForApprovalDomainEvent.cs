using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events;

/// <summary>Raised by <c>ExpenseClaim.SubmitForApproval()</c> so the shared workflow platform can start
/// routing the claim's Manager/Finance approval chain -- see
/// <c>Features/Workflow/Integration/HrExpenseClaim/StartExpenseClaimApprovalWorkflowHandler</c>.</summary>
public sealed class ExpenseClaimSubmittedForApprovalDomainEvent(Guid expenseClaimId, Guid employeeId) : IDomainEvent
{
    public Guid ExpenseClaimId { get; } = expenseClaimId;

    public Guid EmployeeId { get; } = employeeId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
