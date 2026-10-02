using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Customers.Commands.AssignCustomerGroup;

public sealed class AssignCustomerGroupCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AssignCustomerGroupCommand, Result>
{
    public async Task<Result> Handle(AssignCustomerGroupCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Customer>();
        var customer = await repository.GetByIdAsync(request.CustomerId, cancellationToken);

        if (customer is null)
            return Result.Failure(Error.NotFound("Customer.NotFound", $"Customer '{request.CustomerId}' was not found."));

        if (request.CustomerGroupId is { } groupId
            && !await dbContext.CustomerGroups.AsNoTracking().AnyAsync(g => g.Id == groupId && g.IsActive, cancellationToken))
        {
            return Result.Failure(Error.Validation("Customer.InvalidCustomerGroup", "The specified customer group does not exist or is deactivated."));
        }

        customer.AssignGroup(request.CustomerGroupId);

        repository.Update(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
