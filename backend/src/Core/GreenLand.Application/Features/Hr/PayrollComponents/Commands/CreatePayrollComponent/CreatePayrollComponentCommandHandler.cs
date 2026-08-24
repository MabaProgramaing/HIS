using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollComponents.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollComponents.Commands.CreatePayrollComponent;

public sealed class CreatePayrollComponentCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreatePayrollComponentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePayrollComponentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollComponent>();

        var code = request.Code.Trim().ToUpperInvariant();
        var existing = await repository.FirstOrDefaultAsync(new PayrollComponentByCodeSpec(code), cancellationToken);

        if (existing is not null)
            return Result.Failure<Guid>(Error.Conflict("PayrollComponent.CodeTaken", $"Payroll component code '{code}' is already in use."));

        if (request.FacilityId is not null && await unitOfWork.Repository<Facility>().GetByIdAsync(request.FacilityId.Value, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("Facility.NotFound", $"Facility '{request.FacilityId}' was not found."));

        var component = PayrollComponent.Create(
            request.Code, request.Name, request.ArabicName, request.ComponentType, request.CalculationMethod, request.SourceEventType,
            request.RateValue, request.CalculationOrder, request.RequiresManualAmountPerRun, request.FacilityId, request.EmployeeType, request.MinJobGradeLevel);

        await repository.AddAsync(component, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(component.Id);
    }
}
