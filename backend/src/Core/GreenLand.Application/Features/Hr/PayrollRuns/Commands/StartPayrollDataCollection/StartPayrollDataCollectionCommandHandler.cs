using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.StartPayrollDataCollection;

public sealed class StartPayrollDataCollectionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<StartPayrollDataCollectionCommand, Result>
{
    public async Task<Result> Handle(StartPayrollDataCollectionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollRun>();
        var run = await repository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status != PayrollRunStatus.Draft)
            return Result.Failure(Error.Conflict("PayrollRun.NotDraft", "Only a draft run can start data collection."));

        run.StartDataCollection();
        repository.Update(run);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
