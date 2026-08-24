using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.SetInsuranceProviderActive;

public sealed class SetInsuranceProviderActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetInsuranceProviderActiveCommand, Result>
{
    public async Task<Result> Handle(SetInsuranceProviderActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<InsuranceProvider>();
        var provider = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (provider is null)
            return Result.Failure(Error.NotFound("InsuranceProvider.NotFound", $"Insurance provider '{request.Id}' was not found."));

        if (request.IsActive)
            provider.Activate();
        else
            provider.Deactivate();

        repository.Update(provider);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
