using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Customers.Commands.CreateCustomer;

public sealed class CreateCustomerCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateCustomerCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();

        var codeTaken = await dbContext.Customers.AsNoTracking().AnyAsync(c => c.Code == code, cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("Customer.CodeTaken", $"Customer code '{code}' is already in use."));

        Customer customer;

        try
        {
            customer = Customer.Create(request.Code, request.Name, request.Email, request.CreditLimit, request.PaymentTermsDays);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Customer.Invalid", ex.Message));
        }

        await unitOfWork.Repository<Customer>().AddAsync(customer, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(customer.Id);
    }
}
