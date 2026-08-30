using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.CompletePayrollExceptionReview;

/// <summary>Spec §48 financial-controls gap-analysis finding: <see cref="PayrollRun.HasExceptions"/> was
/// purely informational -- a run with real exceptions could complete exception review and proceed to
/// approval with nobody ever confirming they were reviewed. <see cref="CompletePayrollExceptionReviewCommand.AcknowledgeExceptions"/>
/// is the real gate now, the same guard-then-fail-with-explicit-override shape
/// <c>CompleteOffboardingClearanceCommand.AcknowledgeOutstandingBalance</c> already established for a
/// different financial risk (an outstanding loan balance at termination).</summary>
public sealed class CompletePayrollExceptionReviewCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CompletePayrollExceptionReviewCommand, Result>
{
    public async Task<Result> Handle(CompletePayrollExceptionReviewCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollRun>();
        var run = await repository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status != PayrollRunStatus.Validated)
            return Result.Failure(Error.Conflict("PayrollRun.NotValidated", "Only a validated run can complete exception review."));

        if (run.HasExceptions && !request.AcknowledgeExceptions)
        {
            return Result.Failure(Error.Conflict(
                "PayrollRun.ExceptionsNotAcknowledged",
                $"This run has exceptions that must be acknowledged before exception review can complete: {run.ExceptionSummary}"));
        }

        run.CompleteExceptionReview();
        repository.Update(run);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
