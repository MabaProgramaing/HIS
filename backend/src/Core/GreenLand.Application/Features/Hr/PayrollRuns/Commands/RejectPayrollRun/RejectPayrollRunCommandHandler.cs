using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Integration.HrPayroll;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.RejectPayrollRun;

public sealed class RejectPayrollRunCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RejectPayrollRunCommand, Result>
{
    public async Task<Result> Handle(RejectPayrollRunCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollRun>();
        var run = await repository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status != PayrollRunStatus.PendingApproval || run.CurrentApprovalStage is null)
            return Result.Failure(Error.Conflict("PayrollRun.NotPendingApproval", "This run is not awaiting approval."));

        if (await PayrollWorkflowRoutingGuard.IsRoutedThroughPlatformAsync(dbContext, run.Id, cancellationToken))
            return Result.Failure(Error.Conflict(
                "PayrollRun.RoutedThroughWorkflowPlatform",
                "This run is being routed through the approval workflow platform. Decide it from your workflow tasks instead."));

        var approver = await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken);

        if (approver is null)
            return Result.Failure(Error.Validation("PayrollRun.InvalidApprover", "The specified approver does not exist."));

        if (run.CreatedByUserId is not null && approver.AppUserId == run.CreatedByUserId)
            return Result.Failure(Error.Forbidden("PayrollRun.CannotDecideOwnRun", "You cannot reject a payroll run you created."));

        var stage = run.CurrentApprovalStage.Value;
        var now = dateTimeProvider.UtcNow;

        run.RejectApproval(request.Reason);
        repository.Update(run);

        var approval = PayrollRunApproval.Create(run.Id, stage, request.ApproverId, ApprovalDecision.Rejected, request.Reason, now);
        await unitOfWork.Repository<PayrollRunApproval>().AddAsync(approval, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
