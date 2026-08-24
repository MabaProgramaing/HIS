using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.SetSalaryStepActive;

public sealed class SetSalaryStepActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetSalaryStepActiveCommand, Result>
{
    public async Task<Result> Handle(SetSalaryStepActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SalaryStep>();
        var step = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (step is null)
            return Result.Failure(Error.NotFound("SalaryStep.NotFound", $"Salary step '{request.Id}' was not found."));

        if (request.IsActive)
            step.Activate();
        else
            step.Deactivate();

        repository.Update(step);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
