using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.CustomerGroups.Commands.SetCustomerGroupActive;

public sealed class SetCustomerGroupActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetCustomerGroupActiveCommand, Result>
{
    public async Task<Result> Handle(SetCustomerGroupActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CustomerGroup>();
        var group = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (group is null)
            return Result.Failure(Error.NotFound("CustomerGroup.NotFound", $"Customer group '{request.Id}' was not found."));

        if (request.IsActive)
            group.Reactivate();
        else
            group.Deactivate();

        repository.Update(group);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
