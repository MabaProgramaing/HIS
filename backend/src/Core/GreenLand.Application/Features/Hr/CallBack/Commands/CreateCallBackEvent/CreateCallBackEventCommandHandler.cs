using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CallBack.Commands.CreateCallBackEvent;

public sealed class CreateCallBackEventCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateCallBackEventCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCallBackEventCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is not null;

        if (!employeeExists)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var calledByExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.CalledByEmployeeId, cancellationToken) is not null;

        if (!calledByExists)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.CalledByEmployeeId}' was not found."));

        var callBackEvent = CallBackEvent.Create(request.EmployeeId, request.CallTime, request.CalledByEmployeeId, request.Reason);

        await unitOfWork.Repository<CallBackEvent>().AddAsync(callBackEvent, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(callBackEvent.Id);
    }
}
