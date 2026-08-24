using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Commands.CreatePayrollAccountMapping;

public sealed class CreatePayrollAccountMappingCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreatePayrollAccountMappingCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePayrollAccountMappingCommand request, CancellationToken cancellationToken)
    {
        if (request.PayrollComponentId is not null && await unitOfWork.Repository<PayrollComponent>().GetByIdAsync(request.PayrollComponentId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("PayrollComponent.NotFound", $"Payroll component '{request.PayrollComponentId}' was not found."));

        if (request.CostCenterId is not null && await unitOfWork.Repository<CostCenter>().GetByIdAsync(request.CostCenterId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("CostCenter.NotFound", $"Cost center '{request.CostCenterId}' was not found."));

        var mapping = PayrollAccountMapping.Create(request.ComponentType, request.PayrollComponentId, request.CostCenterId, request.AccountCode, request.AccountName);

        await unitOfWork.Repository<PayrollAccountMapping>().AddAsync(mapping, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(mapping.Id);
    }
}
