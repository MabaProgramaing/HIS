using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LegalHolds.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.LegalHolds.Queries.ListLegalHolds;

public sealed class ListLegalHoldsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListLegalHoldsQuery, Result<IReadOnlyList<LegalHoldDto>>>
{
    public async Task<Result<IReadOnlyList<LegalHoldDto>>> Handle(ListLegalHoldsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.LegalHolds.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(h => h.EmployeeId == request.EmployeeId);

        if (!request.IncludeLifted)
            query = query.Where(h => h.LiftedAt == null);

        var joined =
            from h in query
            join e in dbContext.Employees.AsNoTracking() on h.EmployeeId equals e.Id
            orderby h.PlacedAt descending
            select new LegalHoldDto(h.Id, h.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, h.Reason, h.CaseReference,
                h.PlacedByUserId, h.PlacedAt, h.LiftedByUserId, h.LiftedAt, h.LiftedAt == null);

        var holds = await joined.ToListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<LegalHoldDto>>(holds);
    }
}
