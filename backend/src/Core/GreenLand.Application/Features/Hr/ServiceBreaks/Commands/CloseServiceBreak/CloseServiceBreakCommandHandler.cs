using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ServiceBreaks.Commands.CloseServiceBreak;

public sealed class CloseServiceBreakCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CloseServiceBreakCommand, Result>
{
    public async Task<Result> Handle(CloseServiceBreakCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ServiceBreak>();
        var serviceBreak = await repository.GetByIdAsync(request.ServiceBreakId, cancellationToken);

        if (serviceBreak is null)
            return Result.Failure(Error.NotFound("ServiceBreak.NotFound", $"Service break '{request.ServiceBreakId}' was not found."));

        if (serviceBreak.BreakEnd is not null)
            return Result.Failure(Error.Conflict("ServiceBreak.AlreadyClosed", "This service break already has an end date."));

        if (request.BreakEnd < serviceBreak.BreakStart)
            return Result.Failure(Error.Validation("ServiceBreak.InvalidBreakEnd", "Break end date cannot be before the break start date."));

        serviceBreak.Close(request.BreakEnd);
        repository.Update(serviceBreak);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
