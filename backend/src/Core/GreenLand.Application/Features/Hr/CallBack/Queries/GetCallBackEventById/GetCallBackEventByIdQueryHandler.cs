using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CallBack.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CallBack.Queries.GetCallBackEventById;

public sealed class GetCallBackEventByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCallBackEventByIdQuery, Result<CallBackEventDto>>
{
    public async Task<Result<CallBackEventDto>> Handle(GetCallBackEventByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from c in dbContext.CallBackEvents.AsNoTracking()
            where c.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            join cb in dbContext.Employees.AsNoTracking() on c.CalledByEmployeeId equals cb.Id
            select new CallBackEventDto(
                c.Id, c.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, c.CallTime, c.CalledByEmployeeId,
                cb.Name.FirstName + " " + cb.Name.LastName, c.Reason, c.ArrivalAt, c.DepartureAt, c.WorkedHours,
                c.Compensation, c.Status.ToString()))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<CallBackEventDto>(Error.NotFound("CallBackEvent.NotFound", $"Call-back event '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
