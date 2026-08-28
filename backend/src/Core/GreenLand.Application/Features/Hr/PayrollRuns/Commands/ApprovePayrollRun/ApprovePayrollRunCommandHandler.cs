using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Integration.HrPayroll;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.ApprovePayrollRun;

public sealed class ApprovePayrollRunCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApprovePayrollRunCommand, Result>
{
    public async Task<Result> Handle(ApprovePayrollRunCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollRun>();
        var run = await repository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status != PayrollRunStatus.PendingApproval || run.CurrentApprovalStage is null)
            return Result.Failure(Error.Conflict("PayrollRun.NotPendingApproval", "This run is not awaiting approval."));

        // Once the shared workflow platform has actually started an instance for this run, it owns the
        // decision until a terminal outcome comes back through ApplyPayrollWorkflowOutcomeHandler (which
        // calls this same handler directly -- by then the instance is terminal and this check passes).
        if (await PayrollWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, run.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "PayrollRun.RoutedThroughWorkflowPlatform",
                "This run is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        var approver = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken);

        if (approver is null)
            return Result.Failure(Error.Validation("PayrollRun.InvalidApprover", "The specified approver does not exist."));

        // The core maker/checker requirement even outside the workflow platform's scope: whoever created
        // this run can never also be the one who approves it.
        if (run.CreatedByUserId is not null && approver.AppUserId == run.CreatedByUserId)
            return Result.Failure(Error.Forbidden("PayrollRun.CannotDecideOwnRun", "You cannot approve a payroll run you created."));

        var stage = run.CurrentApprovalStage.Value;
        var now = dateTimeProvider.UtcNow;

        run.AdvanceApproval(now);
        repository.Update(run);

        var approval = PayrollRunApproval.Create(run.Id, stage, request.ApproverId, ApprovalDecision.Approved, request.Comments, now);
        await unitOfWork.Repository<PayrollRunApproval>().AddAsync(approval, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
