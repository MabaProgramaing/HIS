using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Benefits.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Benefits.Queries.GetBenefitEnrollmentById;

public sealed class GetBenefitEnrollmentByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetBenefitEnrollmentByIdQuery, Result<BenefitEnrollmentDto>>
{
    public async Task<Result<BenefitEnrollmentDto>> Handle(GetBenefitEnrollmentByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from en in dbContext.BenefitEnrollments.AsNoTracking()
            where en.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on en.EmployeeId equals e.Id
            join p in dbContext.BenefitPlans.AsNoTracking() on en.BenefitPlanId equals p.Id
            join d in dbContext.EmployeeDependents.AsNoTracking() on en.DependentId equals d.Id into dependentJoin
            from d in dependentJoin.DefaultIfEmpty()
            select new BenefitEnrollmentDto(
                en.Id, en.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, en.BenefitPlanId, p.Name,
                en.DependentId, d == null ? null : d.FullName, en.EffectiveFrom, en.EffectiveTo,
                en.EmployerCostOverride, en.EmployeeCostOverride, en.Status.ToString(), en.TerminationReason, en.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<BenefitEnrollmentDto>(Error.NotFound("BenefitEnrollment.NotFound", $"Benefit enrollment '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
