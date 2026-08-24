using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.UpdateInsuranceProvider;

public sealed class UpdateInsuranceProviderCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateInsuranceProviderCommand, Result>
{
    public async Task<Result> Handle(UpdateInsuranceProviderCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<InsuranceProvider>();
        var provider = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (provider is null)
            return Result.Failure(Error.NotFound("InsuranceProvider.NotFound", $"Insurance provider '{request.Id}' was not found."));

        provider.Update(request.Name, request.ContactInfo);

        repository.Update(provider);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
