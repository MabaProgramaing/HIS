using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.ValidatePayrollRun;

public sealed class ValidatePayrollRunCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ValidatePayrollRunCommand, Result>
{
    public async Task<Result> Handle(ValidatePayrollRunCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollRun>();
        var run = await repository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status != PayrollRunStatus.Calculated)
            return Result.Failure(Error.Conflict("PayrollRun.NotCalculated", "Only a calculated run can be validated."));

        run.Validate();
        repository.Update(run);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
