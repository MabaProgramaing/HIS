using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.CarePlans.Commands.RecordCarePlanProgress;

public sealed class RecordCarePlanProgressCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<RecordCarePlanProgressCommand, Result>
{
    public async Task<Result> Handle(RecordCarePlanProgressCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CarePlan>();
        var carePlan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (carePlan is null)
            return Result.Failure(Error.NotFound("CarePlan.NotFound", $"Care plan '{request.Id}' was not found."));

        try
        {
            carePlan.RecordProgress(request.Progress);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("CarePlan.InvalidStatus", ex.Message));
        }

        repository.Update(carePlan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
