using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceDesk.DTOs;
using GreenLand.Application.Features.Hr.ServiceDesk.Queries.GetHrTicketById;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.ServiceDesk;

public sealed record EssGetMyTicketByIdQuery(Guid Id) : IQuery<Result<HrTicketDto>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssGetMyTicketByIdQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssGetMyTicketByIdQuery, Result<HrTicketDto>>
{
    public async Task<Result<HrTicketDto>> Handle(EssGetMyTicketByIdQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<HrTicketDto>(employeeResult.FirstError);

        var result = await new GetHrTicketByIdQueryHandler(dbContext).Handle(new GetHrTicketByIdQuery(request.Id), cancellationToken);

        if (result.IsFailure)
            return result;

        if (result.Value.EmployeeId != employeeResult.Value.Id)
            return Result.Failure<HrTicketDto>(Error.Forbidden("Ess.NotYourTicket", "You can only view your own tickets."));

        return result;
    }
}
