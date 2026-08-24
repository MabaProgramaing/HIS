using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.SetSalaryBandActive;

public sealed class SetSalaryBandActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetSalaryBandActiveCommand, Result>
{
    public async Task<Result> Handle(SetSalaryBandActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SalaryBand>();
        var band = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (band is null)
            return Result.Failure(Error.NotFound("SalaryBand.NotFound", $"Salary band '{request.Id}' was not found."));

        if (request.IsActive)
            band.Activate();
        else
            band.Deactivate();

        repository.Update(band);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
