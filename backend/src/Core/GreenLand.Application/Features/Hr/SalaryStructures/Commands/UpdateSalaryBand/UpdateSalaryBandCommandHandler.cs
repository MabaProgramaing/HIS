using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.SalaryStructures.Commands.UpdateSalaryBand;

public sealed class UpdateSalaryBandCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateSalaryBandCommand, Result>
{
    public async Task<Result> Handle(UpdateSalaryBandCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SalaryBand>();
        var band = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (band is null)
            return Result.Failure(Error.NotFound("SalaryBand.NotFound", $"Salary band '{request.Id}' was not found."));

        band.UpdateRange(request.MinSalary, request.MidSalary, request.MaxSalary);

        repository.Update(band);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
