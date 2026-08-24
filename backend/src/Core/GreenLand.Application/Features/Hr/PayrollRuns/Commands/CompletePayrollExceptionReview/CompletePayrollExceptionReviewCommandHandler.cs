using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.CompletePayrollExceptionReview;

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

        run.CompleteExceptionReview();
        repository.Update(run);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
