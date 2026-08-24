using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Insurance.Commands.CreateInsurancePlan;

public sealed class CreateInsurancePlanCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateInsurancePlanCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateInsurancePlanCommand request, CancellationToken cancellationToken)
    {
        if (await unitOfWork.Repository<InsuranceProvider>().GetByIdAsync(request.InsuranceProviderId, cancellationToken) is null)
            return Result.Failure<Guid>(Error.NotFound("InsuranceProvider.NotFound", $"Insurance provider '{request.InsuranceProviderId}' was not found."));

        var codeTaken = await dbContext.InsurancePlans.AsNoTracking().AnyAsync(p => p.Code == request.Code.Trim().ToUpper(), cancellationToken);

        if (codeTaken)
            return Result.Failure<Guid>(Error.Conflict("InsurancePlan.CodeTaken", $"Plan code '{request.Code}' is already in use."));

        var plan = InsurancePlan.Create(
            request.InsuranceProviderId, request.Code, request.Name, request.CoverageType,
            request.DefaultEmployeeContribution, request.DefaultEmployerContribution, request.CoverageDetails);

        await unitOfWork.Repository<InsurancePlan>().AddAsync(plan, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(plan.Id);
    }
}
