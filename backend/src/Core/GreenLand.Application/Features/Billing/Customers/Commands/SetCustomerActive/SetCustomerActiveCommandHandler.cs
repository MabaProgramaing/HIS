using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;

namespace GreenLand.Application.Features.Billing.Customers.Commands.SetCustomerActive;

public sealed class SetCustomerActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetCustomerActiveCommand, Result>
{
    public async Task<Result> Handle(SetCustomerActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Customer>();

        var customer = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (customer is null)
            return Result.Failure(Error.NotFound("Customer.NotFound", $"Customer '{request.Id}' was not found."));

        if (request.IsActive)
            customer.Reactivate();
        else
            customer.Deactivate();

        repository.Update(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
