using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollComponents.Commands.UpdatePayrollComponent;

public sealed class UpdatePayrollComponentCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdatePayrollComponentCommand, Result>
{
    public async Task<Result> Handle(UpdatePayrollComponentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollComponent>();
        var component = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (component is null)
            return Result.Failure(Error.NotFound("PayrollComponent.NotFound", $"Payroll component '{request.Id}' was not found."));

        if (request.FacilityId is not null && await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId.Value, cancellationToken) is null)
            return Result.Failure(Error.NotFound("Facility.NotFound", $"Facility '{request.FacilityId}' was not found."));

        component.Update(
            request.Name, request.ArabicName, request.CalculationMethod, request.SourceEventType, request.RateValue,
            request.CalculationOrder, request.RequiresManualAmountPerRun, request.FacilityId, request.EmployeeType, request.MinJobGradeLevel);

        repository.Update(component);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
