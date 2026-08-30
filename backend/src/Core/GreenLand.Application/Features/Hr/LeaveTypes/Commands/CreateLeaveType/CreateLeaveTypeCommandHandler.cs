using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveTypes.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.LeaveTypes.Commands.CreateLeaveType;

public sealed class CreateLeaveTypeCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateLeaveTypeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateLeaveTypeCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<LeaveType>();

        var code = request.Code.Trim().ToUpperInvariant();
        var existing = await repository.FirstOrDefaultAsync(new LeaveTypeByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("LeaveType.CodeTaken", $"Leave type code '{code}' is already in use."));

        var leaveType = LeaveType.Create(request.Code, request.Name, request.IsPaid, request.ArabicName, request.IsUsedForLateArrivalDeduction);

        await repository.AddAsync(leaveType, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(leaveType.Id);
    }
}
