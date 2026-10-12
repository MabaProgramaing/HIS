using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Customers.Commands.LinkCustomerToPatient;

public sealed class LinkCustomerToPatientCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<LinkCustomerToPatientCommand, Result>
{
    public async Task<Result> Handle(LinkCustomerToPatientCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Customer>();
        var customer = await repository.GetByIdAsync(request.CustomerId, cancellationToken);

        if (customer is null)
            return Result.Failure(Error.NotFound("Customer.NotFound", $"Customer '{request.CustomerId}' was not found."));

        if (request.PatientId is { } patientId)
        {
            if (!await dbContext.Patients.AsNoTracking().AnyAsync(p => p.Id == patientId, cancellationToken))
                return Result.Failure(Error.Validation("Customer.InvalidPatient", "The specified patient does not exist."));

            var taken = await dbContext.Customers.AsNoTracking()
                .Where(c => c.PatientId == patientId && c.Id != customer.Id)
                .Select(c => c.Code)
                .FirstOrDefaultAsync(cancellationToken);

            if (taken is not null)
                return Result.Failure(Error.Conflict("Customer.PatientAlreadyLinked", $"That patient already has account {taken}."));
        }

        customer.LinkToPatient(request.PatientId);

        repository.Update(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
