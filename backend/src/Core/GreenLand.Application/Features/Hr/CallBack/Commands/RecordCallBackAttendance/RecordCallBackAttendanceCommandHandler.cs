using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CallBack.Commands.RecordCallBackAttendance;

public sealed class RecordCallBackAttendanceCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RecordCallBackAttendanceCommand, Result>
{
    public async Task<Result> Handle(RecordCallBackAttendanceCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CallBackEvent>();
        var callBackEvent = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (callBackEvent is null)
            return Result.Failure(Error.NotFound("CallBackEvent.NotFound", $"Call-back event '{request.Id}' was not found."));

        if (request.DepartureAt <= request.ArrivalAt)
            return Result.Failure(Error.Validation("CallBackEvent.InvalidPeriod", "Departure must be after arrival."));

        callBackEvent.RecordAttendance(request.ArrivalAt, request.DepartureAt, request.WorkedHours, request.Compensation);

        repository.Update(callBackEvent);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
