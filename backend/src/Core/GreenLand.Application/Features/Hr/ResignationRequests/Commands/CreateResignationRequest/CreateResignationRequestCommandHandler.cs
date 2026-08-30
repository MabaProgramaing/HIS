using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ResignationRequests.Commands.CreateResignationRequest;

public sealed class CreateResignationRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateResignationRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateResignationRequestCommand request, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<Guid>(Error.NotFound("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        if (employee.EmploymentStatus is EmploymentStatus.Terminated or EmploymentStatus.Retired or EmploymentStatus.Deceased)
            return Result.Failure<Guid>(Error.Conflict("ResignationRequest.AlreadyTerminated", "This employee has already left the organization."));

        var hasOpenRequest = await dbContext.ResignationRequests.AsNoTracking()
            .AnyAsync(r => r.EmployeeId == request.EmployeeId && r.Status == ResignationRequestStatus.Submitted, cancellationToken);

        if (hasOpenRequest)
            return Result.Failure<Guid>(Error.Conflict("ResignationRequest.AlreadyOpen", "This employee already has a resignation request awaiting a decision."));

        var resignationRequest = ResignationRequest.Submit(request.EmployeeId, request.RequestedLastWorkingDate, request.Reason);

        await unitOfWork.Repository<ResignationRequest>().AddAsync(resignationRequest, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(resignationRequest.Id);
    }
}
