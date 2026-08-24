using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollComponents.Commands.SetPayrollComponentActive;

public sealed class SetPayrollComponentActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetPayrollComponentActiveCommand, Result>
{
    public async Task<Result> Handle(SetPayrollComponentActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollComponent>();
        var component = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (component is null)
            return Result.Failure(Error.NotFound("PayrollComponent.NotFound", $"Payroll component '{request.Id}' was not found."));

        if (request.IsActive)
            component.Activate();
        else
            component.Deactivate();

        repository.Update(component);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
