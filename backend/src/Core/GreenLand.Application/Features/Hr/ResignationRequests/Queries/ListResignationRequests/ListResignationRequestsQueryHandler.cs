using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ResignationRequests.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ResignationRequests.Queries.ListResignationRequests;

public sealed class ListResignationRequestsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListResignationRequestsQuery, Result<IReadOnlyList<ResignationRequestDto>>>
{
    public async Task<Result<IReadOnlyList<ResignationRequestDto>>> Handle(ListResignationRequestsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ResignationRequests.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(r => r.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(r => r.Status == request.Status);

        var items = await (
            from r in query
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            orderby r.Id descending
            select new ResignationRequestDto(
                r.Id, r.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, r.RequestedLastWorkingDate,
                r.Reason, r.Status.ToString(), r.DecisionComments, r.OffboardingCaseId, r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ResignationRequestDto>>(items);
    }
}
