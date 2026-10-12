using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Customers.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Customers.Queries.ListCustomers;

public sealed class ListCustomersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCustomersQuery, Result<IReadOnlyList<CustomerDto>>>
{
    public async Task<Result<IReadOnlyList<CustomerDto>>> Handle(ListCustomersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Customers.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(c => c.IsActive);

        var customers = await query
            .OrderBy(c => c.Code)
            .Select(c => new CustomerDto(c.Id, c.Code, c.Name, c.Email, c.CreditLimit, c.PaymentTermsDays, c.IsActive, c.CustomerGroupId, c.CurrencyCode, c.PatientId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CustomerDto>>(customers);
    }
}
