using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceDesk.DTOs;
using GreenLand.Application.Features.Hr.ServiceDesk.Queries.ListHrTickets;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.ServiceDesk;

public sealed record EssListMyTicketsQuery(TicketStatus? Status = null, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<HrTicketDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyTicketsQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyTicketsQuery, Result<PagedResult<HrTicketDto>>>
{
    public async Task<Result<PagedResult<HrTicketDto>>> Handle(EssListMyTicketsQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<PagedResult<HrTicketDto>>(employeeResult.FirstError);

        var query = new ListHrTicketsQuery(
            employeeResult.Value.Id, null, null, request.Status, Math.Max(1, request.PageNumber), Math.Clamp(request.PageSize, 1, 100));

        return await new ListHrTicketsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
