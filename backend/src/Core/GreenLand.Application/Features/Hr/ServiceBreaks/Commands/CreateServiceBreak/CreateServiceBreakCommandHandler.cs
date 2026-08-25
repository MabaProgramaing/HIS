using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ServiceBreaks.Commands.CreateServiceBreak;

public sealed class CreateServiceBreakCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateServiceBreakCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateServiceBreakCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.EmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.Validation("Employee.NotFound", $"Employee '{request.EmployeeId}' was not found."));

        var serviceBreak = ServiceBreak.Create(
            request.EmployeeId, request.BreakStart, request.BreakEnd, request.Reason,
            request.CountsAgainstSeniority, request.CountsAgainstLeave, request.CountsAgainstBenefits, request.CountsAgainstEndOfService,
            request.Notes);

        await unitOfWork.Repository<ServiceBreak>().AddAsync(serviceBreak, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(serviceBreak.Id);
    }
}
