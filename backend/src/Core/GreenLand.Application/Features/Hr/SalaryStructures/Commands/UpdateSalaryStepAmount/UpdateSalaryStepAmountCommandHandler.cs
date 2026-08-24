using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.UpdateSalaryStepAmount;

public sealed class UpdateSalaryStepAmountCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateSalaryStepAmountCommand, Result>
{
    public async Task<Result> Handle(UpdateSalaryStepAmountCommand request, CancellationToken cancellationToken)
    {
        var stepRepository = unitOfWork.Repository<SalaryStep>();
        var step = await stepRepository.GetByIdAsync(request.Id, cancellationToken);

        if (step is null)
            return Result.Failure(Error.NotFound("SalaryStep.NotFound", $"Salary step '{request.Id}' was not found."));

        var band = await unitOfWork.Repository<SalaryBand>().GetByIdAsync(step.SalaryBandId, cancellationToken);

        if (band is not null && (request.Amount < band.MinSalary || request.Amount > band.MaxSalary))
            return Result.Failure(Error.Validation("SalaryStep.OutOfRange", $"Step amount must be between {band.MinSalary} and {band.MaxSalary} for this band."));

        step.UpdateAmount(request.Amount);

        stepRepository.Update(step);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
