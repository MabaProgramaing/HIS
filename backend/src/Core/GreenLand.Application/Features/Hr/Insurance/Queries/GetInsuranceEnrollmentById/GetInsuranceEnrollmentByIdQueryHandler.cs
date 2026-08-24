using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Insurance.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Insurance.Queries.GetInsuranceEnrollmentById;

public sealed class GetInsuranceEnrollmentByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetInsuranceEnrollmentByIdQuery, Result<InsuranceEnrollmentDto>>
{
    public async Task<Result<InsuranceEnrollmentDto>> Handle(GetInsuranceEnrollmentByIdQuery request, CancellationToken cancellationToken)
    {
        var row = await (
            from en in dbContext.InsuranceEnrollments.AsNoTracking()
            where en.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on en.EmployeeId equals e.Id
            join p in dbContext.InsurancePlans.AsNoTracking() on en.InsurancePlanId equals p.Id
            join pr in dbContext.InsuranceProviders.AsNoTracking() on p.InsuranceProviderId equals pr.Id
            select new { en, e, p, pr })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
            return Result.Failure<InsuranceEnrollmentDto>(Error.NotFound("InsuranceEnrollment.NotFound", $"Insurance enrollment '{request.Id}' was not found."));

        var dependentNames = await (
            from link in dbContext.InsuranceEnrollmentDependents.AsNoTracking()
            where link.InsuranceEnrollmentId == request.Id
            join d in dbContext.EmployeeDependents.AsNoTracking() on link.EmployeeDependentId equals d.Id
            select d.FullName)
            .ToListAsync(cancellationToken);

        var dto = new InsuranceEnrollmentDto(
            row.en.Id, row.en.EmployeeId, row.e.Name.FirstName + " " + row.e.Name.LastName, row.en.InsurancePlanId, row.p.Name, row.pr.Name,
            row.p.CoverageType.ToString(), row.en.StartDate, row.en.EndDate, row.en.EmployeeContribution, row.en.EmployerContribution,
            row.en.CardNumber, row.en.Status.ToString(), row.en.ApprovedBy, row.en.ApprovedAt, row.en.RejectionReason, row.en.TerminationReason,
            dependentNames, row.en.CreatedAt);

        return Result.Success(dto);
    }
}
