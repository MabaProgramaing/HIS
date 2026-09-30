using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.SalesChannels.Commands.SetSalesChannelActive;

public sealed class SetSalesChannelActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetSalesChannelActiveCommand, Result>
{
    public async Task<Result> Handle(SetSalesChannelActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SalesChannel>();

        var entity = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (entity is null)
            return Result.Failure(Error.NotFound("SalesChannel.NotFound", $"SalesChannel '{request.Id}' was not found."));

        if (request.IsActive)
            entity.Reactivate();
        else
            entity.Deactivate();

        repository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
