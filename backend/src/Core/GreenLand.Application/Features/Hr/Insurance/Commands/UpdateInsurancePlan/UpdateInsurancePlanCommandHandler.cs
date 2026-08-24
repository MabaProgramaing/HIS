using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.UpdateInsurancePlan;

public sealed class UpdateInsurancePlanCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateInsurancePlanCommand, Result>
{
    public async Task<Result> Handle(UpdateInsurancePlanCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<InsurancePlan>();
        var plan = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (plan is null)
            return Result.Failure(Error.NotFound("InsurancePlan.NotFound", $"Insurance plan '{request.Id}' was not found."));

        plan.Update(request.Name, request.DefaultEmployeeContribution, request.DefaultEmployerContribution, request.CoverageDetails);

        repository.Update(plan);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
