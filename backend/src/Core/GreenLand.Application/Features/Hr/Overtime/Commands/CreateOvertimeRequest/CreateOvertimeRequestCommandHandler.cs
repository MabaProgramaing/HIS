using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Overtime.Commands.CreateOvertimeRequest;

public sealed class CreateOvertimeRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateOvertimeRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOvertimeRequestCommand request, CancellationToken cancellationToken)
    {
        var employeeExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is not null;

        if (!employeeExists)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var requestedByExists = await unitOfWork.Repository<Employee>().GetByIdAsync(request.RequestedByEmployeeId, cancellationToken) is not null;

        if (!requestedByExists)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.RequestedByEmployeeId}' was not found."));

        var duplicateExists = await dbContext.OvertimeRequests.AsNoTracking().AnyAsync(
            o => o.EmployeeId == request.EmployeeId && o.OvertimeDate == request.OvertimeDate && o.Status != OvertimeStatus.Rejected,
            cancellationToken);

        if (duplicateExists)
            return Result.Failure<Guid>(Error.Conflict("OvertimeRequest.DuplicateForDate", "An active overtime request already exists for this employee on this date."));

        var overtimeRequest = OvertimeRequest.Create(
            request.EmployeeId, request.RequestedByEmployeeId, request.Type, request.OvertimeDate, request.RequestedHours, request.Reason);

        await unitOfWork.Repository<OvertimeRequest>().AddAsync(overtimeRequest, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(overtimeRequest.Id);
    }
}
