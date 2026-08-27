using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Salespeople.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Salespeople.Queries.ListSalespeople;

public sealed class ListSalespeopleQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalespeopleQuery, Result<IReadOnlyList<SalespersonDto>>>
{
    public async Task<Result<IReadOnlyList<SalespersonDto>>> Handle(ListSalespeopleQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Salespeople.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(s => s.IsActive);

        var salespeople = await query
            .OrderBy(s => s.Code)
            .Select(s => new SalespersonDto(s.Id, s.Code, s.Name, s.Email, s.CommissionPercentage, s.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SalespersonDto>>(salespeople);
    }
}
