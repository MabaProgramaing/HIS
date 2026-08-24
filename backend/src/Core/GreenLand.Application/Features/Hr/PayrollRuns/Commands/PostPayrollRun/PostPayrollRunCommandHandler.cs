using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.PostPayrollRun;

public sealed class PostPayrollRunCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<PostPayrollRunCommand, Result>
{
    public async Task<Result> Handle(PostPayrollRunCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollRun>();
        var run = await repository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status != PayrollRunStatus.BankPaymentGenerated)
            return Result.Failure(Error.Conflict("PayrollRun.NoBankPayment", "Only a run with a generated bank payment batch can be posted."));

        run.Post();
        repository.Update(run);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
