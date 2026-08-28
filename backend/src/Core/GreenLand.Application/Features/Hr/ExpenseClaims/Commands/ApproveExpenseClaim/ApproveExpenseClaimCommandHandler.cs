using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Integration.HrExpenseClaim;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.ApproveExpenseClaim;

public sealed class ApproveExpenseClaimCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApproveExpenseClaimCommand, Result>
{
    public async Task<Result> Handle(ApproveExpenseClaimCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ExpenseClaim>();
        var claim = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (claim is null)
            return Result.Failure(Error.NotFound("ExpenseClaim.NotFound", $"Expense claim '{request.Id}' was not found."));

        if (claim.Status != ExpenseClaimStatus.Pending || claim.CurrentStage is null)
            return Result.Failure(Error.Conflict("ExpenseClaim.NotPendingApproval", "This claim is not awaiting approval."));

        // Once the shared workflow platform has actually started an instance for this claim, it owns the
        // decision until a terminal outcome comes back through ApplyExpenseClaimWorkflowOutcomeHandler
        // (which calls this same handler directly -- by then the instance is terminal and this check passes).
        if (await ExpenseClaimWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, claim.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "ExpenseClaim.RoutedThroughWorkflowPlatform",
                "This claim is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is null)
            return Result.Failure(Error.Validation("ExpenseClaim.InvalidApprover", "The specified approver does not exist."));

        if (request.ApproverId == claim.EmployeeId)
            return Result.Failure(Error.Forbidden("ExpenseClaim.CannotApproveOwnRequest", "You cannot approve your own expense claim."));

        var stage = claim.CurrentStage.Value;
        var now = dateTimeProvider.UtcNow;

        claim.AdvanceApproval();
        repository.Update(claim);

        var approval = ExpenseClaimApproval.Create(claim.Id, stage, request.ApproverId, ApprovalDecision.Approved, request.Comments, now);
        await unitOfWork.Repository<ExpenseClaimApproval>().AddAsync(approval, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
