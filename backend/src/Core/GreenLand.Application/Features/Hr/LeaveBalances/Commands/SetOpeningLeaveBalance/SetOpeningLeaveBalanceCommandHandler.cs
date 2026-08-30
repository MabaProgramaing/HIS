using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Commands.SetOpeningLeaveBalance;

public sealed class SetOpeningLeaveBalanceCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetOpeningLeaveBalanceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SetOpeningLeaveBalanceCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var leaveType = await unitOfWork.Repository<LeaveType>().GetByIdAsync(request.LeaveTypeId, cancellationToken);

        if (leaveType is null)
            return Result.Failure<Guid>(Error.NotFound("LeaveType.NotFound", $"Leave type '{request.LeaveTypeId}' was not found."));

        var result = await LeaveLedgerPoster.PostOpeningBalanceAsync(
            unitOfWork, request.EmployeeId, request.LeaveTypeId, request.PolicyYear, request.OpeningBalance,
            request.EffectiveDate, request.Notes, cancellationToken);

        if (result.IsFailure)
            return Result.Failure<Guid>(result.FirstError);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(result.Value.Id);
    }
}
