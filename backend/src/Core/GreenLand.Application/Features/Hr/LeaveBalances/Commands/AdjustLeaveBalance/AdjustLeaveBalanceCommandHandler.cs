using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LeaveBalances.Commands.AdjustLeaveBalance;

public sealed class AdjustLeaveBalanceCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<AdjustLeaveBalanceCommand, Result>
{
    public async Task<Result> Handle(AdjustLeaveBalanceCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (await unitOfWork.Repository<LeaveType>().GetByIdAsync(request.LeaveTypeId, cancellationToken) is null)
            return Result.Failure(Error.NotFound("LeaveType.NotFound", $"Leave type '{request.LeaveTypeId}' was not found."));

        if (string.IsNullOrWhiteSpace(request.Notes))
            return Result.Failure(Error.Validation("LeaveBalance.NotesRequired", "A note explaining the adjustment is required."));

        var (balance, isNew) = await LeaveLedgerPoster.GetOrCreateBalanceAsync(unitOfWork, request.EmployeeId, request.LeaveTypeId, request.PolicyYear, cancellationToken);

        await LeaveLedgerPoster.PostAsync(
            unitOfWork, balance, isNew, LeaveLedgerEntryType.Adjustment, request.SignedAmount,
            DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime), "ManualAdjustment", null, request.Notes, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
