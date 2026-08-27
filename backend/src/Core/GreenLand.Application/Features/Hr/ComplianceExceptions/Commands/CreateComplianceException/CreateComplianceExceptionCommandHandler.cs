using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ComplianceExceptions.Commands.CreateComplianceException;

public sealed class CreateComplianceExceptionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateComplianceExceptionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateComplianceExceptionCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverEmployeeId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.Validation("Employee.NotFound", $"Employee '{request.ApproverEmployeeId}' was not found."));

        var exception = ComplianceException.Create(
            request.Requirement, request.Reason, request.ApproverEmployeeId, request.RiskDescription, request.CompensatingControl,
            request.StartDate, request.ExpirationDate);

        await unitOfWork.Repository<ComplianceException>().AddAsync(exception, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(exception.Id);
    }
}
