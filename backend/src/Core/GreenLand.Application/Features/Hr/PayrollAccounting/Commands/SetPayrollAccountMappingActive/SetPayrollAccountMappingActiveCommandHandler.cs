using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollAccounting.Commands.SetPayrollAccountMappingActive;

public sealed class SetPayrollAccountMappingActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetPayrollAccountMappingActiveCommand, Result>
{
    public async Task<Result> Handle(SetPayrollAccountMappingActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollAccountMapping>();
        var mapping = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (mapping is null)
            return Result.Failure(Error.NotFound("PayrollAccountMapping.NotFound", $"Payroll account mapping '{request.Id}' was not found."));

        if (request.IsActive)
            mapping.Activate();
        else
            mapping.Deactivate();

        repository.Update(mapping);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
